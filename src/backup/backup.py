"""lifeos-backup: encrypted daily copy of PostgreSQL and the file volumes, with a restore test (ADR 0043).

Every night: pg_dump, then one restic snapshot holding the dump and the files, then the old snapshots are
removed. Every week the last snapshot is read back, its files are compared and its database is restored into
a throwaway PostgreSQL inside this container. The LifeOS database and volumes are only ever read.

Commands: serve (default), once (back up now), test (restore test now), restore FOLDER (copy the last
snapshot there), health (container health check).

Configuration (environment):
    BACKUP_REPOSITORY           restic repository, off the server (s3:https://…, sftp:…, b2:…)
    BACKUP_PASSWORD             encrypts the repository; without it the copies are unreadable
    POSTGRES_CONNECTION_STRING  same value as the API (Npgsql string or postgres:// address)
    BACKUP_HOUR                 Paris hour of the backup (default 3)
"""

from __future__ import annotations

import json
import logging
import os
import shutil
import subprocess
import sys
import tempfile
import time
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Any
from urllib.parse import parse_qs, unquote, urlsplit
from zoneinfo import ZoneInfo

PARIS = ZoneInfo("Europe/Paris")
FILES = Path(os.getenv("BACKUP_FILES", "/files"))    # the named volumes, one folder each, read-only
STATE = Path(os.getenv("BACKUP_STATE", "/state"))    # progress and restic cache (named volume)
DUMP_NAME = "database.dump"
KEEP = ["--keep-daily", "7", "--keep-weekly", "5", "--keep-monthly", "12"]
TEST_EVERY = timedelta(days=7)
RETRY_AFTER = timedelta(hours=1)
LATE_AFTER = timedelta(hours=36)
TEST_LATE_AFTER = timedelta(days=10)

log = logging.getLogger("lifeos-backup")


class BackupError(Exception):
    pass


# ── Configuration ─────────────────────────────────────────────────────────────────────────────

SSL_MODES = {"disable": "disable", "allow": "allow", "prefer": "prefer", "require": "require",
             "verifyca": "verify-ca", "verifyfull": "verify-full"}
NPGSQL_KEYS = {"host": "PGHOST", "server": "PGHOST", "port": "PGPORT", "database": "PGDATABASE", "db": "PGDATABASE",
               "username": "PGUSER", "userid": "PGUSER", "user": "PGUSER", "password": "PGPASSWORD", "pwd": "PGPASSWORD",
               "sslmode": "PGSSLMODE"}


def split_npgsql(text: str) -> list[tuple[str, str]]:
    """Pairs of a "Key=Value;…" string; a value with a ; or an = is quoted, its own quote doubled."""
    pairs, i = [], 0
    while i < len(text):
        equal = text.find("=", i)
        if equal < 0:
            break
        key, i = text[i:equal].strip(" ;"), equal + 1
        while i < len(text) and text[i] == " ":
            i += 1
        if i < len(text) and text[i] in "'\"":
            quote, value, i = text[i], "", i + 1
            while i < len(text):
                if text[i] == quote:
                    if text[i + 1:i + 2] != quote:
                        break
                    i += 1
                value, i = value + text[i], i + 1
            end = text.find(";", i)
        else:
            end = text.find(";", i)
            value = text[i:end if end >= 0 else None].strip()
        pairs.append((key, value))
        i = len(text) if end < 0 else end + 1
    return pairs


def postgres_environment(connection: str) -> dict[str, str]:
    """The PG* variables of a connection string, so that no password appears in a command line."""
    result = {"PGPORT": "5432"}
    if connection.startswith(("postgres://", "postgresql://")):
        url = urlsplit(connection)
        result |= {"PGHOST": url.hostname or "", "PGPORT": str(url.port or 5432), "PGDATABASE": unquote(url.path.lstrip("/")),
                   "PGUSER": unquote(url.username or ""), "PGPASSWORD": unquote(url.password or "")}
        if mode := parse_qs(url.query).get("sslmode"):
            result["PGSSLMODE"] = mode[0]
    else:
        for key, value in split_npgsql(connection):
            name = NPGSQL_KEYS.get(key.lower().replace(" ", ""))
            if name == "PGSSLMODE":
                value = SSL_MODES.get(value.lower().replace("-", ""), "prefer")
            if name:
                result[name] = value
    missing = [name for name in ("PGHOST", "PGDATABASE", "PGUSER") if not result.get(name)]
    if missing:
        raise BackupError(f"POSTGRES_CONNECTION_STRING is incomplete ({', '.join(missing)})")
    return result


def configured() -> bool:
    return all(os.getenv(name) for name in ("BACKUP_REPOSITORY", "BACKUP_PASSWORD", "POSTGRES_CONNECTION_STRING"))


# ── Commands ──────────────────────────────────────────────────────────────────────────────────

def run(command: list[str], env: dict[str, str] | None = None, ok: tuple[int, ...] = (0,)) -> subprocess.CompletedProcess[str]:
    done = subprocess.run(command, env=os.environ | (env or {}), text=True, capture_output=True)
    if done.returncode not in ok:
        raise BackupError(f"{command[0]} {command[1] if len(command) > 1 else ''}: {done.stderr.strip()[-600:] or done.returncode}")
    return done


def restic(*arguments: str, ok: tuple[int, ...] = (0,)) -> subprocess.CompletedProcess[str]:
    return run(["restic", *arguments], {
        "RESTIC_REPOSITORY": os.environ["BACKUP_REPOSITORY"], "RESTIC_PASSWORD": os.environ["BACKUP_PASSWORD"],
        "RESTIC_CACHE_DIR": str(STATE / "cache"),
    }, ok)


def open_repository() -> None:
    """Creates the repository only when restic says it does not exist (code 10), never on a network or password error."""
    if restic("cat", "config", ok=(0, 10)).returncode == 10:
        log.info("new repository")
        restic("init")


def volumes() -> list[str]:
    """The mounted volumes. A folder that is not a mount would back up nothing without a word."""
    folders = sorted(path for path in FILES.iterdir() if path.is_dir()) if FILES.is_dir() else []
    if not folders:
        raise BackupError(f"no volume is mounted under {FILES}")
    if unmounted := [path.name for path in folders if not os.path.ismount(path)]:
        raise BackupError(f"not mounted: {', '.join(unmounted)}")
    return [path.name for path in folders]


def back_up() -> str:
    names = volumes()
    open_repository()
    restic("unlock")  # locks left by a container stopped in the middle; live ones are kept
    with tempfile.TemporaryDirectory(prefix="lifeos-dump-") as folder:
        dump = Path(folder) / DUMP_NAME
        # The database first: a file added meanwhile is a harmless extra, a missing one would be a hole.
        run(["pg_dump", "--format=custom", f"--file={dump}"], postgres_environment(os.environ["POSTGRES_CONNECTION_STRING"]))
        fixed = STATE / DUMP_NAME  # always the same path in the snapshots
        shutil.move(dump, fixed)
    try:
        # Code 3 (a file could not be read) is a failure: an incomplete copy must not look like a good one.
        restic("backup", "--quiet", "--host", "lifeos", "--group-by", "host", str(fixed), str(FILES))
        size = fixed.stat().st_size
    finally:
        fixed.unlink(missing_ok=True)
    restic("forget", "--quiet", "--host", "lifeos", "--group-by", "host", *KEEP, "--prune")
    return f"database {size // 1024} KB, {len(names)} volumes"


def restore(target: Path) -> None:
    restic("restore", "latest", "--quiet", "--host", "lifeos", "--target", str(target), "--verify")


def test_restore() -> str:
    """Reads the last snapshot back and restores its database into a PostgreSQL that lives only for the test."""
    restic("check", "--quiet", "--read-data-subset=5%")
    with tempfile.TemporaryDirectory(prefix="lifeos-restore-") as folder:
        root = Path(folder)
        restore(root / "snapshot")
        snapshot = root / "snapshot"
        dump = snapshot / str(STATE).lstrip("/") / DUMP_NAME
        restored = sum(1 for path in (snapshot / str(FILES).lstrip("/")).rglob("*") if path.is_file())
        cluster = root / "cluster"
        cluster.mkdir()
        # PostgreSQL refuses root: the temporary server belongs to the image's postgres user.
        for path in (root, cluster):
            shutil.chown(path, "postgres", "postgres")
        as_postgres = ["su-exec" if shutil.which("su-exec") else "gosu", "postgres"]
        run([*as_postgres, "initdb", "--auth=trust", "--encoding=UTF8", "--locale=C", str(cluster)])
        server = {"PGHOST": str(cluster), "PGPORT": "5499", "PGUSER": "postgres", "PGDATABASE": "restored", "PGPASSWORD": "", "PGSSLMODE": "disable"}
        run([*as_postgres, "pg_ctl", "-w", "-D", str(cluster), "-l", str(cluster / "log"), "-o",
             f"-c listen_addresses='' -c unix_socket_directories={cluster} -p 5499", "start"])
        try:
            run(["createdb", "restored"], server | {"PGDATABASE": "postgres"})
            run(["pg_restore", "--exit-on-error", "--no-owner", "--no-privileges", "--dbname=restored", str(dump)], server)

            def number(sql: str) -> int:
                return int(run(["psql", "-XAtc", sql], server).stdout.strip() or 0)

            tables = number("select count(*) from information_schema.tables where table_type = 'BASE TABLE' and table_schema not in ('pg_catalog', 'information_schema')")
            households = number("select count(*) from households.households") if tables else 0
        finally:
            run([*as_postgres, "pg_ctl", "-D", str(cluster), "-m", "immediate", "stop"])
        if not tables or not households:
            raise BackupError(f"the restored database is empty ({tables} tables, {households} households)")
        return f"{tables} tables, {households} households, {restored} files"


# ── Progress ──────────────────────────────────────────────────────────────────────────────────

def read_state() -> dict[str, Any]:
    try:
        return json.loads((STATE / "status.json").read_text())
    except (OSError, ValueError):
        return {}


def note(**values: Any) -> dict[str, Any]:
    state = read_state() | values
    temporary = STATE / "status.json.new"
    temporary.write_text(json.dumps(state, indent=2))
    temporary.replace(STATE / "status.json")
    return state


def moment(state: dict[str, Any], key: str) -> datetime | None:
    return datetime.fromisoformat(state[key]) if state.get(key) else None


def last_planned(now: datetime, hour: int) -> datetime:
    """The most recent planned backup time, at a Paris hour."""
    local = now.astimezone(PARIS)
    planned = local.replace(hour=hour, minute=0, second=0, microsecond=0)
    return (planned if planned <= local else planned - timedelta(days=1)).astimezone(timezone.utc)


def is_due(state: dict[str, Any], now: datetime, hour: int) -> bool:
    """Due when no backup succeeded since the last planned time; a failed one is tried again after an hour."""
    done, failed = moment(state, "backupAt"), moment(state, "failedAt")
    if done and done >= last_planned(now, hour):
        return False
    return not failed or now - failed >= RETRY_AFTER


def test_is_due(state: dict[str, Any], now: datetime) -> bool:
    tested = moment(state, "testAt")
    return not tested or now - tested >= TEST_EVERY - timedelta(hours=2)


def problem(state: dict[str, Any], now: datetime) -> str | None:
    """What the health check reports; a first backup has 36 hours to succeed."""
    since = moment(state, "startedAt") or now
    if now - (moment(state, "backupAt") or since) > LATE_AFTER:
        return f"no backup for more than 36 hours: {state.get('error') or 'unknown reason'}"
    if state.get("testError"):
        return f"restore test failed: {state['testError']}"
    if now - (moment(state, "testAt") or since) > TEST_LATE_AFTER:
        return "no restore test for more than 10 days"
    return None


def attempt_backup() -> bool:
    try:
        summary = back_up()
        note(backupAt=datetime.now(timezone.utc).isoformat(), backup=summary, error=None, failedAt=None)
        log.info("backup done: %s", summary)
        return True
    except Exception as error:
        note(failedAt=datetime.now(timezone.utc).isoformat(), error=str(error))
        log.error("backup failed: %s", error)
        return False


def attempt_test() -> bool:
    try:
        summary = test_restore()
        note(testAt=datetime.now(timezone.utc).isoformat(), test=summary, testError=None)
        log.info("restore test passed: %s", summary)
        return True
    except Exception as error:
        note(testError=str(error))
        log.error("restore test failed: %s", error)
        return False


def serve() -> None:
    if not configured():
        log.info("idle: set BACKUP_REPOSITORY and BACKUP_PASSWORD to back LifeOS up")
        while True:
            time.sleep(3600)
    hour = int(os.getenv("BACKUP_HOUR") or 3)
    if not read_state().get("startedAt"):
        note(startedAt=datetime.now(timezone.utc).isoformat())
    while True:
        if is_due(read_state(), datetime.now(timezone.utc), hour) and attempt_backup() \
                and test_is_due(read_state(), datetime.now(timezone.utc)):
            attempt_test()
        time.sleep(60)


def main(arguments: list[str]) -> int:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s", stream=sys.stdout)
    command = arguments[0] if arguments else "serve"
    if command == "health":
        found = problem(read_state(), datetime.now(timezone.utc)) if configured() else None
        print(found or "ok")
        return 1 if found else 0
    if command == "serve":
        serve()
    if not configured():
        log.error("BACKUP_REPOSITORY, BACKUP_PASSWORD and POSTGRES_CONNECTION_STRING are required")
        return 2
    if command == "once":
        return 0 if attempt_backup() else 1
    if command == "test":
        return 0 if attempt_test() else 1
    if command == "restore" and len(arguments) == 2:
        restore(Path(arguments[1]))
        return 0
    log.error("unknown command: %s", " ".join(arguments))
    return 2


if __name__ == "__main__":
    # PID 1 ignores SIGTERM unless a handler is set: `docker stop` would wait ten seconds.
    import signal
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))
    sys.exit(main(sys.argv[1:]))
