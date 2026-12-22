#!/bin/sh
# Runs the built image against a real PostgreSQL: backup, restore test, restored files, then the failures that must show.
# Usage: tests/end_to_end.sh IMAGE
set -eu
image=$1
id=lifeos-backup-test-$$
cleanup() {
  docker rm -f "$id-db" >/dev/null 2>&1 || true
  docker volume rm -f "$id-repo" "$id-state" "$id-foods" >/dev/null 2>&1 || true
  docker network rm "$id" >/dev/null 2>&1 || true
}
trap cleanup EXIT
fail() { echo "FAILED: $1"; exit 1; }

docker network create "$id" >/dev/null
docker run -d --name "$id-db" --network "$id" -e POSTGRES_PASSWORD='p;w' postgres:16-alpine >/dev/null
until docker exec "$id-db" psql -h 127.0.0.1 -U postgres -c 'select 1' >/dev/null 2>&1; do sleep 1; done
docker exec "$id-db" psql -qU postgres -c "create schema households; create table households.households (id int primary key, name text); insert into households.households values (1, 'Foyer été')"
docker run --rm -v "$id-foods:/data" postgres:16-alpine sh -c 'mkdir /data/a && echo pomme > /data/a/1.txt && chmod -R 700 /data && chown -R 1654 /data'

backup() {
  docker run --rm --network "$id" -v "$id-repo:/repo" -v "$id-state:/state" -v "$id-foods:/files/foods:ro" \
    -e BACKUP_REPOSITORY=/repo -e BACKUP_PASSWORD="${password-secret}" \
    -e POSTGRES_CONNECTION_STRING="Host=${host-$id-db};Database=postgres;Username=postgres;Password=\"p;w\"" "$@"
}

backup "$image" once || fail "backup"
backup "$image" once || fail "second backup"
backup "$image" test || fail "restore test"
backup "$image" health || fail "health after a backup"
backup --entrypoint sh "$image" -c 'python3 /app/backup.py restore /tmp/r && grep -q pomme /tmp/r/files/foods/a/1.txt && test -s /tmp/r/state/database.dump' || fail "restored files"
if password=wrong backup "$image" once; then fail "a wrong password must fail"; fi
if host=nowhere backup "$image" once; then fail "an unreachable database must fail"; fi
docker exec "$id-db" psql -qU postgres -c 'delete from households.households'
backup "$image" once || fail "backup of the emptied database"
if backup "$image" test; then fail "an empty database must fail the restore test"; fi
if backup "$image" health; then fail "a failed restore test must show in the health check"; fi
docker run --rm "$image" health || fail "an idle container is healthy"
echo "end to end: ok"
