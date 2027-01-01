# Controle financeiro: importação, metas por categoria e avisos

O objetivo é não depender de lançar gasto por gasto. Você manda o extrato ou a fatura,
o app categoriza tudo, resume o mês e, a partir da sua meta de economia, cria limites por
categoria e avisa quando você chega perto deles.

## Como fica o uso no dia a dia

O front (`finance-front`) virou um app web instalável. No iPhone ele fica na tela inicial como um app comum, com quatro abas: **Mês**, **Importar**, **Metas** e **Ajustes**.

1. No app do banco, exporte o extrato da conta e/ou a fatura do cartão em **OFX** (de preferência) ou **CSV** e salve em Arquivos.
2. Na aba **Importar**, escolha o arquivo. O app diz quantos lançamentos entraram e, se algum limite passou de 80% ou de 100%, avisa na hora (e manda notificação).
3. A aba **Mês** mostra quanto entrou, saiu e sobrou, para onde foi o dinheiro e os lançamentos sem categoria.
4. Lançamento caiu em "Outros"? Escolha a categoria uma vez na aba Mês: o app cria uma regra e aplica aos parecidos e aos próximos extratos.
5. A aba **Metas** mostra cada limite com barra de progresso; dá para recalcular ou fixar um valor à mão.
6. Em **Ajustes** ficam a meta de economia, as notificações e o quanto cada categoria é essencial.

### Instalar no iPhone

1. Abra o endereço do front no **Safari** e faça login.
2. Toque em **Compartilhar** e depois em **Adicionar à Tela de Início**.
3. Abra o app pelo ícone novo. Em **Ajustes**, toque em **Ligar notificações** e permita.

As notificações no iPhone exigem iOS 16.4 ou mais novo e só funcionam com o app aberto pela tela inicial, não pelo Safari.

Quanto mais vezes você importar no mês (uma vez por semana já ajuda), mais cedo chegam os avisos.

## Importação

- **OFX** 1.x e 2.x: Nubank, Itaú, Bradesco, Inter, Santander, BB, Caixa e outros.
- **CSV do Nubank**: fatura (`date,title,amount`, gasto positivo) e conta (`Data,Valor,Identificador,Descrição`).
- **CSV genérico**: colunas de data, valor e descrição, separadas por `,` ou `;`, valores `1.234,56` ou `1234.56`, com ou sem linhas antes do cabeçalho.
- **PDF não é suportado**: a leitura de PDF de banco é pouco confiável; o app pede OFX/CSV.

Importar o mesmo arquivo de novo não duplica nada: cada lançamento guarda o identificador do banco (FITID) ou um hash de data, valor e descrição.
Use sempre o mesmo formato para a mesma conta (só OFX ou só CSV), porque os identificadores dos dois formatos são diferentes.

Pagamento de fatura, transferência entre contas e aplicações ficam na categoria "Transferências e fatura" ou "Investimentos", que são do tipo `Ignore`: não contam como gasto, então importar conta e cartão juntos não conta o mesmo dinheiro duas vezes.

## Categorias e regras

Na primeira importação o app cria categorias padrão com regras para nomes comuns (iFood, Uber, Steam, Netflix, Mercado Livre, farmácias, postos etc.). Cada categoria tem:

- `kind`: `Expense` (gasto), `Income` (receita) ou `Ignore` (fora das contas).
- `essentiality`: de 1 (supérfluo) a 5 (essencial). É o que decide de onde o app corta primeiro.

| Nível | Exemplo padrão | Corte máximo |
|---|---|---|
| 1 Supérfluo | Jogos, Lazer | 80% |
| 2 Baixa | Delivery, Restaurantes, Compras, Assinaturas | 50% |
| 3 Média | Esporte, Outros | 25% |
| 4 Alta | Mercado, Transporte, Educação | 10% |
| 5 Essencial | Moradia, Contas da casa, Saúde, Impostos | 0% |

Uma regra casa quando o texto aparece como palavra inteira na descrição (sem acento, maiúsculas): `BAR` pega "Bar do Zé" mas não "Barbearia". Regras suas têm prioridade 100 e sempre ganham das padrão.
Compras dentro de jogos no iPhone costumam vir como `APPLE.COM/BILL`, que por padrão vai para "Assinaturas e apps"; se no seu caso for quase sempre jogo, corrija um lançamento para Jogos e a regra passa a valer.

## Meta de economia e limites

`PUT /api/budgets/goal` com `{ "monthlyAmount": 1000, "monthlyIncome": 8000 }` (renda é opcional; sem ela, usa a média das receitas importadas).
No app: aba Ajustes, "Meta de economia".

Como o limite é calculado (`BudgetPlanner`):

1. Base de cada categoria = média do gasto nos últimos meses (padrão 3) **que têm lançamentos**.
2. Se renda − gastos médios já cobre a meta, o limite é a própria média.
3. Se não cobre, o app corta o que falta começando pelas categorias de nível 1, na proporção do gasto de cada uma, até o corte máximo do nível; se ainda faltar, passa para o nível 2, e assim por diante.
4. Se nem o corte máximo fecha a meta, os limites ficam no máximo e a resposta diz quanto falta.

Exemplo: renda R$ 8.000, gasto médio R$ 8.000 (Jogos 3.000, Lazer 1.000, Delivery 2.000, Moradia 2.000) e meta de R$ 1.000. O corte de R$ 1.000 sai só dos supérfluos: Jogos fica com R$ 2.250 e Lazer com R$ 750.

Os limites do mês são gerados sozinhos na primeira importação do mês (se houver meta) ou com `POST /api/budgets/generate`. Você pode fixar um limite à mão (`PUT /api/budgets/{categoryId}`), e a geração automática respeita esse valor e recalcula o resto.

## Avisos

A cada importação com lançamentos do mês atual, o app compara gasto e limite de cada categoria e avisa **uma vez aos 80%** e **uma vez aos 100%**. Os avisos viram notificação nos aparelhos que ligaram as notificações, voltam na resposta de `POST /api/import` e ficam em `GET /api/budgets/alerts`.

Como os dados chegam pela importação, o aviso sai quando você importa. Importar uma vez por semana já dá tempo de segurar o gasto.

## Notificações (Web Push)

A API manda as notificações direto para o serviço de push da Apple (ou do navegador), sem pacote externo e sem serviço pago. Para ligar:

1. Gere um par de chaves uma vez:

   ```bash
   cd financecontrol
   dotnet run -- generate-vapid-keys
   ```

2. No Render, adicione as duas linhas que o comando imprime como variáveis de ambiente: `Push__VapidPublicKey` e `Push__VapidPrivateKey`. Opcional: `Push__Subject` (padrão `https://myfinancecontrol.vercel.app`).
3. Depois do deploy, no app instalado, vá em Ajustes e ligue as notificações. O botão de teste confirma que chegou.

Sem as chaves, a API funciona normalmente e só não manda notificação.

No plano free do Render o serviço dorme depois de um tempo parado; a primeira tela do dia pode demorar até um minuto para carregar.

## Banco de dados no Hetzner

O Postgres grátis do Render expira, então o banco fica no servidor Hetzner, num container com os dados em disco, TLS obrigatório e backup diário. Os arquivos estão em `deploy/hetzner-postgres/`.

1. No servidor, como root, siga o `deploy/hetzner-postgres/README.md`: instala o Docker (se faltar), copia os arquivos para `/opt/financedb`, roda `setup.sh` e agenda o backup.
2. O `setup.sh` gera a senha (fica só em `/opt/financedb/.env`) e imprime a connection string no terminal.
3. **Firewall:** no console da Hetzner, crie um Firewall para o servidor liberando a porta TCP 5432 só para os IPs de saída do Render (no painel do Render: serviço `financecontrol-backend` → Connect → Outbound). Use o Firewall da Hetzner, não o `ufw`: o Docker abre a porta por fora do `ufw`.
4. No Render, em Environment, troque o valor de `ConnectionStrings__DefaultConnection` pela connection string impressa e salve com deploy. Na subida, a API cria as tabelas sozinha.
5. Confira em `https://financecontrol-backend.onrender.com/health`: `database: ok`.

Se o banco estiver fora do ar, a API tenta 5 vezes, sobe mesmo assim e `/health` responde 503, em vez de reiniciar sem parar.

Restaurar um backup:

```bash
gunzip -c /opt/financedb/backups/financedb-AAAA-MM-DD.sql.gz | docker compose -f /opt/financedb/docker-compose.yml exec -T postgres psql -U financeapp -d financedb
```

## Endpoints novos

| Método | Rota | O que faz |
|---|---|---|
| POST | `/api/import` | Importa OFX/CSV (`file`, opcional `account`, `positiveIsExpense`) |
| GET | `/api/reports/monthly?year=&month=` | Resumo do mês + limites |
| GET | `/api/reports/history?months=6` | Entradas, saídas e sobra por mês |
| GET/POST/PUT/DELETE | `/api/categories` | Categorias |
| GET/POST/DELETE | `/api/categories/rules` | Regras |
| POST | `/api/categories/recategorize` | Reaplica regras (padrão: só o que está em Outros) |
| PATCH | `/api/transactions/{id}/category` | Corrige a categoria e cria regra |
| GET/PUT | `/api/budgets/goal` | Meta de economia |
| POST | `/api/budgets/generate` | Recalcula limites do mês |
| GET | `/api/budgets` | Limites e gasto do mês |
| PUT/DELETE | `/api/budgets/{categoryId}` | Limite manual |
| GET | `/api/budgets/alerts` | Avisos de limite do mês |
| GET | `/health` | API e banco no ar (503 quando o banco não responde) |
| GET | `/api/push/public-key` | Chave pública para assinar notificações |
| POST | `/api/push/subscribe` e `/api/push/unsubscribe` | Liga ou desliga as notificações de um aparelho |
| POST | `/api/push/test` | Manda uma notificação de teste |

## Testes

```bash
dotnet test tests/FinanceControl.Tests
```

Os testes cobrem a leitura de OFX/CSV, a categorização, o cálculo dos limites, os avisos, o resumo mensal e a criptografia das notificações (conferida com o exemplo oficial da RFC 8291). Eles compilam só a pasta `Domain/`, sem banco e sem os pacotes da API.
