# Postgres do financecontrol no Hetzner

Passo a passo completo em `docs/controle-financeiro.md`, seção "Banco de dados no Hetzner".

Resumo, no servidor (como root):

```bash
# 1. Docker, se ainda não tiver
curl -fsSL https://get.docker.com | sh

# 2. Arquivos deste diretório em /opt/financedb
git clone https://github.com/elitonjr1/financecontrol /tmp/fc
mkdir -p /opt/financedb && cp /tmp/fc/deploy/hetzner-postgres/* /opt/financedb/ && rm -rf /tmp/fc

# 3. Sobe o banco e mostra a connection string
/opt/financedb/setup.sh

# 4. Backup diário às 3h15
(crontab -l 2>/dev/null; echo "15 3 * * * /opt/financedb/backup.sh") | crontab -
```
