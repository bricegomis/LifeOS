import sys
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import backup  # noqa: E402

NOW = datetime(2026, 12, 22, 12, 0, tzinfo=timezone.utc)


def ago(**delta: float) -> str:
    return (NOW - timedelta(**delta)).isoformat()


class ConnectionTests(unittest.TestCase):
    def test_npgsql_string(self) -> None:
        env = backup.postgres_environment("Host=db;Port=5433;Database=lifeos;Username=me;Password=\"a;b=c\"\"d\";SSL Mode=VerifyFull;Pooling=true")
        self.assertEqual(env, {"PGHOST": "db", "PGPORT": "5433", "PGDATABASE": "lifeos", "PGUSER": "me", "PGPASSWORD": "a;b=c\"d", "PGSSLMODE": "verify-full"})

    def test_unquoted_password_keeps_its_equal_signs(self) -> None:
        self.assertEqual(backup.postgres_environment("Server=db;Database=l;User Id=me;Password=a==")["PGPASSWORD"], "a==")

    def test_address(self) -> None:
        env = backup.postgres_environment("postgres://me:p%40ss@db/lifeos?sslmode=require")
        self.assertEqual(env, {"PGHOST": "db", "PGPORT": "5432", "PGDATABASE": "lifeos", "PGUSER": "me", "PGPASSWORD": "p@ss", "PGSSLMODE": "require"})

    def test_incomplete_string_is_refused_without_showing_it(self) -> None:
        with self.assertRaises(backup.BackupError) as raised:
            backup.postgres_environment("Host=db;Password=secret")
        self.assertNotIn("secret", str(raised.exception))


class ScheduleTests(unittest.TestCase):
    def test_planned_hour_is_in_paris_all_year(self) -> None:
        self.assertEqual(backup.last_planned(NOW, 3), datetime(2026, 12, 22, 2, tzinfo=timezone.utc))
        self.assertEqual(backup.last_planned(datetime(2026, 7, 1, 0, 30, tzinfo=timezone.utc), 3), datetime(2026, 6, 30, 1, tzinfo=timezone.utc))

    def test_due_once_a_day_and_at_the_first_start(self) -> None:
        self.assertTrue(backup.is_due({}, NOW, 3))
        self.assertFalse(backup.is_due({"backupAt": ago(hours=9)}, NOW, 3))
        self.assertTrue(backup.is_due({"backupAt": ago(hours=11)}, NOW, 3))

    def test_a_failure_waits_an_hour(self) -> None:
        self.assertFalse(backup.is_due({"failedAt": ago(minutes=30)}, NOW, 3))
        self.assertTrue(backup.is_due({"failedAt": ago(minutes=61)}, NOW, 3))

    def test_restore_test_every_week(self) -> None:
        self.assertTrue(backup.test_is_due({}, NOW))
        self.assertFalse(backup.test_is_due({"testAt": ago(days=6)}, NOW))
        self.assertTrue(backup.test_is_due({"testAt": ago(days=7)}, NOW))


class HealthTests(unittest.TestCase):
    def test_healthy_and_late(self) -> None:
        self.assertIsNone(backup.problem({"startedAt": ago(hours=1)}, NOW))
        self.assertIsNone(backup.problem({"backupAt": ago(hours=20), "testAt": ago(days=3), "error": "once"}, NOW))
        self.assertIn("quota", backup.problem({"startedAt": ago(days=90), "backupAt": ago(hours=37), "testAt": ago(days=3), "error": "quota"}, NOW) or "")
        self.assertIn("36 hours", backup.problem({"startedAt": ago(hours=37)}, NOW) or "")

    def test_failed_restore_test_is_reported(self) -> None:
        self.assertIn("empty", backup.problem({"backupAt": ago(hours=1), "testAt": ago(days=1), "testError": "empty"}, NOW) or "")
        self.assertIn("10 days", backup.problem({"backupAt": ago(hours=1), "testAt": ago(days=11)}, NOW) or "")


if __name__ == "__main__":
    unittest.main()
