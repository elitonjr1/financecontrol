using FinanceControl.Data;
using FinanceControl.Domain;
using FinanceControl.Domain.Import;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    public sealed record ImportResult(
        string Format,
        string Account,
        int Read,
        int Imported,
        int Duplicates,
        int Uncategorized,
        IReadOnlyList<string> Months,
        IReadOnlyList<AlertMessage> Alerts);

    public class ImportService
    {
        private readonly FinancasDbContext _db;
        private readonly CategoryService _categories;
        private readonly BudgetService _budgets;
        private readonly BudgetAlertService _alerts;

        public ImportService(FinancasDbContext db, CategoryService categories, BudgetService budgets, BudgetAlertService alerts)
        {
            _db = db;
            _categories = categories;
            _budgets = budgets;
            _alerts = alerts;
        }

        /// <param name="accountName">Nome da conta para agrupar os lançamentos ("Nubank cartão"). Sem ele, vem do arquivo.</param>
        /// <param name="positiveIsExpense">Força a convenção de sinal de CSVs de cartão. Null detecta sozinho.</param>
        /// <param name="sendTelegramAlerts">Manda os avisos de limite pelo Telegram (a importação pelo próprio bot responde no chat).</param>
        public async Task<ImportResult> ImportAsync(Guid userId, string fileName, byte[] bytes, string? accountName = null, bool? positiveIsExpense = null, bool sendTelegramAlerts = true)
        {
            var parsed = StatementParser.Parse(fileName, bytes, positiveIsExpense);
            var account = await GetOrCreateAccountAsync(userId, parsed, accountName);
            var categorizer = await _categories.BuildCategorizerAsync(userId);

            var ids = parsed.Transactions.Select(t => t.ExternalId).ToList();
            var existing = (await _db.Transactions
                    .Where(t => t.AccountId == account.Id && t.ExternalId != null && ids.Contains(t.ExternalId))
                    .Select(t => t.ExternalId!)
                    .ToListAsync())
                .ToHashSet();

            var imported = new List<Transaction>();
            foreach (var p in parsed.Transactions)
            {
                if (p.Amount == 0 || existing.Contains(p.ExternalId))
                    continue;

                var category = categorizer.Resolve(p.Description, p.Amount);
                imported.Add(new Transaction
                {
                    UserId = userId,
                    AccountId = account.Id,
                    Type = p.Amount < 0 ? "Expense" : "Income",
                    Amount = Math.Abs(p.Amount),
                    Category = category.Name,
                    CategoryId = category.Id,
                    Description = p.Description,
                    Date = AppClock.ToStoredDate(p.Date),
                    ExternalId = p.ExternalId,
                });
                existing.Add(p.ExternalId);
            }

            _db.Transactions.AddRange(imported);
            await _db.SaveChangesAsync();

            var months = parsed.Transactions
                .Select(t => (t.Date.Year, t.Date.Month))
                .Distinct()
                .OrderBy(m => m)
                .Select(m => $"{m.Year}-{m.Month:00}")
                .ToList();

            // Os limites só valem para o mês corrente: é onde ainda dá para mudar o gasto.
            var (year, month) = AppClock.CurrentMonth();
            var alerts = new List<AlertMessage>();
            if (imported.Any(t => t.Date.Year == year && t.Date.Month == month))
            {
                await _budgets.EnsureBudgetsAsync(userId, year, month);
                alerts = await _alerts.CheckAsync(userId, year, month, sendTelegramAlerts);
            }

            var uncategorized = imported.Count(t => CategoryService.IsFallback(t.Category));
            return new ImportResult(parsed.Format, account.Description, parsed.Transactions.Count, imported.Count, parsed.Transactions.Count - imported.Count, uncategorized, months, alerts);
        }

        private async Task<Account> GetOrCreateAccountAsync(Guid userId, StatementParseResult parsed, string? accountName)
        {
            var kind = parsed.IsCreditCard ? "cartão" : "conta";
            var key = !string.IsNullOrWhiteSpace(accountName)
                ? "nome:" + TextNormalizer.Normalize(accountName)
                : $"{parsed.Format}:{TextNormalizer.Normalize(parsed.BankName)}:{parsed.AccountNumber}:{kind}";

            var account = await _db.Accounts.FirstOrDefaultAsync(a => a.UserId == userId && a.ExternalKey == key);
            if (account is not null)
                return account;

            account = new Account
            {
                UserId = userId,
                ExternalKey = key,
                Type = parsed.IsCreditCard ? "CreditCard" : "Checking",
                Description = !string.IsNullOrWhiteSpace(accountName)
                    ? accountName.Trim()
                    : $"{(string.IsNullOrWhiteSpace(parsed.BankName) ? "Importado" : parsed.BankName)} ({kind})",
            };
            _db.Accounts.Add(account);
            await _db.SaveChangesAsync();
            return account;
        }
    }
}
