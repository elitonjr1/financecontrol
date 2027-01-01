#!/usr/bin/env bash
# Backup diário: guarda um dump comprimido por dia e apaga os de mais de 14 dias.
# Agende com: crontab -e  →  15 3 * * * /opt/financedb/backup.sh
set -euo pipefail
cd "$(dirname "$0")"
docker compose exec -T postgres pg_dump -U financeapp -d financedb --no-owner \
  | gzip > "backups/financedb-$(date +%F).sql.gz"
find backups -name 'financedb-*.sql.gz' -mtime +14 -delete
