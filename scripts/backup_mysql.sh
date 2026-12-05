#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
set -a
source .env
set +a
umask 077
DEST="${BACKUP_PATH:-./backups}"
mkdir -p "$DEST"
FILE="$DEST/inovelas-$(date +%Y%m%d-%H%M%S).sql.gz"
docker compose exec -T db sh -c 'exec mysqldump --single-transaction --routines --triggers -uroot -p"$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE"' | gzip -9 > "$FILE"
find "$DEST" -type f -name 'inovelas-*.sql.gz' -mtime +"${RETENTION_DAYS:-14}" -delete
printf 'Backup criado: %s\n' "$FILE"
