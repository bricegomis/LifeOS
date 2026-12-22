# pg_dump must be at least as recent as the server it reads; the server binaries serve the weekly restore test.
FROM postgres:18-alpine

COPY --from=restic/restic:0.18.1 /usr/bin/restic /usr/local/bin/restic
RUN apk add --no-cache python3 tzdata openssh-client-default
COPY backup.py /app/backup.py

# Runs as root: the file volumes belong to several users and are mounted read-only.
ENV PYTHONUNBUFFERED=1
HEALTHCHECK --interval=5m --timeout=10s --start-period=30s CMD ["python3", "/app/backup.py", "health"]
ENTRYPOINT ["python3", "/app/backup.py"]
CMD ["serve"]
