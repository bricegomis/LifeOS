# lifeos-backup

Encrypted nightly copy of PostgreSQL and the file volumes, off the server, with a weekly restore test
([ADR 0043](../../docs/architecture/decisions/0043-backups.md)). Restoring: [exploitation](../../docs/exploitation.md).

| Variable | Role |
| --- | --- |
| `BACKUP_REPOSITORY` | restic repository: `s3:https://…/bucket`, `sftp:…`, `b2:bucket:path` |
| `BACKUP_PASSWORD` | Encrypts the repository; kept outside the server |
| `POSTGRES_CONNECTION_STRING` | Same value as the API |
| `BACKUP_HOUR` | Optional; Paris hour, `3` by default |
| `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` | For an S3 repository; other storages use restic's own variables |

Without the first two the container stays idle. `/files` holds one read-only mount per volume, `/state` the progress and
restic's cache.

```bash
python3 -m unittest discover -s tests
docker build -t lifeos-backup:dev .
tests/end_to_end.sh lifeos-backup:dev
```
