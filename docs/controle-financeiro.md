# Controle financeiro: importação, metas por categoria e avisos

O objetivo é não depender de lançar gasto por gasto. Você manda o extrato ou a fatura,
o app categoriza tudo, resume o mês e, a partir da sua meta de economia, cria limites por
categoria e avisa quando você chega perto deles.

## Como fica o uso no dia a dia

1. No app do banco, exporte o extrato da conta e/ou a fatura do cartão em **OFX** (de preferência) ou **CSV**.
2. Compartilhe o arquivo com o bot do Telegram (ou mande por `POST /api/import`).
3. O bot responde quantos lançamentos entraram e, se algum limite passou de 80% ou de 100%, avisa na hora.
4. `/resumo` mostra o mês; `/metas` mostra cada limite.
5. Lançamento caiu em "Outros"? Corrija uma vez (`PATCH /api/transactions/{id}/category`): o app cria uma regra e aplica aos parecidos e aos próximos extratos.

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
Pelo Telegram: `/meta 1000` e `/renda 8000`.

Como o limite é calculado (`BudgetPlanner`):

1. Base de cada categoria = média do gasto nos últimos meses (padrão 3) **que têm lançamentos**.
2. Se renda − gastos médios já cobre a meta, o limite é a própria média.
3. Se não cobre, o app corta o que falta começando pelas categorias de nível 1, na proporção do gasto de cada uma, até o corte máximo do nível; se ainda faltar, passa para o nível 2, e assim por diante.
4. Se nem o corte máximo fecha a meta, os limites ficam no máximo e a resposta diz quanto falta.

Exemplo: renda R$ 8.000, gasto médio R$ 8.000 (Jogos 3.000, Lazer 1.000, Delivery 2.000, Moradia 2.000) e meta de R$ 1.000. O corte de R$ 1.000 sai só dos supérfluos: Jogos fica com R$ 2.250 e Lazer com R$ 750.

Os limites do mês são gerados sozinhos na primeira importação do mês (se houver meta) ou com `POST /api/budgets/generate`. Você pode fixar um limite à mão (`PUT /api/budgets/{categoryId}`), e a geração automática respeita esse valor e recalcula o resto.

## Avisos

A cada importação com lançamentos do mês atual, o app compara gasto e limite de cada categoria e avisa **uma vez aos 80%** e **uma vez aos 100%**. Os avisos vão para o Telegram e também voltam na resposta de `POST /api/import`.

## Telegram

1. No Telegram, fale com o @BotFather, crie um bot e copie o token.
2. No Render, adicione as variáveis `Telegram__BotToken` (o token) e `Telegram__WebhookSecret` (um texto aleatório só seu, letras, números, `_` e `-`).
3. Aponte o webhook do bot para a API:

   ```bash
   curl "https://api.telegram.org/bot<TOKEN>/setWebhook" \
     -d "url=https://financecontrol-backend.onrender.com/api/telegram/webhook" \
     -d "secret_token=<WEBHOOK_SECRET>" \
     -d 'allowed_updates=["message"]'
   ```

4. Logado na API, chame `POST /api/telegram/link`; ele devolve um código de 6 dígitos.
5. Mande `/vincular CODIGO` para o bot. Pronto.

No plano free do Render o serviço dorme depois de um tempo parado; a primeira mensagem pode demorar até um minuto, e o Telegram reenvia sozinho se a API não responder a tempo.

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
| POST/DELETE | `/api/telegram/link` | Liga ou desliga o chat do Telegram |
| POST | `/api/telegram/webhook` | Recebe mensagens do bot |

## Testes

```bash
dotnet test tests/FinanceControl.Tests
```

Os testes cobrem a leitura de OFX/CSV, a categorização, o cálculo dos limites, os avisos e o resumo mensal. Eles compilam só a pasta `Domain/`, sem banco e sem os pacotes da API.
