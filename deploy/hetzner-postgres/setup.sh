#!/usr/bin/env bash
# Prepara e sobe o Postgres. Pode rodar de novo sem perder dados.
set -euo pipefail
cd "$(dirname "$0")"

mkdir -p data certs backups

if [ ! -f .env ]; then
  # hex: sem caracteres que quebrem a connection string
  echo "POSTGRES_PASSWORD=$(openssl rand -hex 24)" > .env
  chmod 600 .env
fi

if [ ! -f certs/server.key ]; then
  openssl req -new -x509 -days 3650 -nodes -subj "/CN=financedb" \
    -keyout certs/server.key -out certs/server.crt
  # O Postgres da imagem oficial roda com o usuário 999 e exige a chave só legível por ele
  chown 999:999 certs/server.key certs/server.crt
  chmod 600 certs/server.key
fi

docker compose up -d

set -a; . ./.env; set +a
IP=$(hostname -I | awk '{print $1}')
echo
echo "Pronto. Connection string para pôr no Render (ConnectionStrings__DefaultConnection):"
echo "Host=${IP};Port=5432;Database=financedb;Username=financeapp;Password=${POSTGRES_PASSWORD};SSL Mode=Require"
