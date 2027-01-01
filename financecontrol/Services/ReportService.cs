using FinanceControl.Data;
using FinanceControl.Domain.Categorization;
using FinanceControl.Domain.Reports;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    /// <summary>Um lançamento já com categoria e tipo resolvidos, pronto para somar.</summary>
    public sealed record LedgerEntry(int Year, int Month, Guid? CategoryId, string Category, string Kind, int Essentiality, decimal SignedAmount)
    {
        public SummaryItem ToSummaryItem() => new(Category, Kind, SignedAmount);
    }

    public class ReportService
    {
        private readonly FinancasDbContext _db;

        public ReportService(FinancasDbContext db) => _db = db;

        /// <summary>
        /// Lê os lançamentos de um intervalo. Lançamentos manuais antigos, sem categoria
        /// ligada, contam como gasto ou receita pelo campo Type e usam o nome digitado.
        /// </summary>
        public async Task<List<LedgerEntry>> LoadAsync(Guid userId, DateTime start, DateTime end)
        {
            var rows = await (
                from t in _db.Transactions
                where t.UserId == userId && t.Date >= start && t.Date < end
                join c in _db.Categories on t.CategoryId equals (Guid?)c.Id into cj
                from c in cj.DefaultIfEmpty()
                select new
                {
                    t.Date,
                    t.Type,
                    t.Amount,
                    t.Category,
                    t.CategoryId,
                    Kind = c != null ? c.Kind : null,
                    Name = c != null ? c.Name : null,
                    Essentiality = c != null ? c.Essentiality : Essentiality.Medium,
                })
                .ToListAsync();

            return rows.Select(r =>
            {
                var signed = r.Type == "Expense" ? -r.Amount : r.Amount;
                var kind = r.Kind ?? (r.Type == "Expense" ? CategoryKind.Expense : CategoryKind.Income);
                var name = r.Name ?? (string.IsNullOrWhiteSpace(r.Category)
                    ? (kind == CategoryKind.Expense ? DefaultCategories.FallbackExpense : DefaultCategories.FallbackIncome)
                    : r.Category);
                return new LedgerEntry(r.Date.Year, r.Date.Month, r.Kind != null ? r.CategoryId : null, name, kind, r.Essentiality, signed);
            }).ToList();
        }

        public async Task<MonthlySummary> GetMonthlyAsync(Guid userId, int year, int month)
        {
            var (start, end) = AppClock.MonthRange(year, month);
            var entries = await LoadAsync(userId, start, end);
            return MonthlySummaryCalculator.Calculate(entries.Select(e => e.ToSummaryItem()));
        }

        public async Task<List<object>> GetHistoryAsync(Guid userId, int months)
        {
            months = Math.Clamp(months, 1, 24);
            var (year, month) = AppClock.CurrentMonth();
            var (firstYear, firstMonth) = AppClock.AddMonths(year, month, -(months - 1));
            var (start, _) = AppClock.MonthRange(firstYear, firstMonth);
            var (_, end) = AppClock.MonthRange(year, month);

            var entries = await LoadAsync(userId, start, end);
            var result = new List<object>();
            for (var i = 0; i < months; i++)
            {
                var (y, m) = AppClock.AddMonths(firstYear, firstMonth, i);
                var summary = MonthlySummaryCalculator.Calculate(entries.Where(e => e.Year == y && e.Month == m).Select(e => e.ToSummaryItem()));
                result.Add(new { year = y, month = m, summary.Income, summary.Expenses, summary.Savings, summary.SavingsRate });
            }
            return result;
        }
    }
}
