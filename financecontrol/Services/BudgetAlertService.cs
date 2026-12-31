using FinanceControl.Data;
using FinanceControl.Domain;
using FinanceControl.Domain.Budgeting;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    public sealed record AlertMessage(string Category, int Threshold, decimal Spent, decimal Limit, string Text);

    public sealed record AlertView(Guid Id, Guid CategoryId, string Category, int Year, int Month, int Threshold, DateTime SentAt, string Text);

    /// <summary>
    /// Depois de cada importação, compara o gasto do mês atual com os limites e
    /// gera um aviso aos 80% e outro aos 100% de cada categoria, uma vez cada.
    /// Os avisos vão como notificação para o app instalado, voltam na resposta da
    /// importação e ficam em GET /api/budgets/alerts.
    /// </summary>
    public class BudgetAlertService
    {
        private readonly FinancasDbContext _db;
        private readonly BudgetService _budgets;
        private readonly PushService _push;

        public BudgetAlertService(FinancasDbContext db, BudgetService budgets, PushService push)
        {
            _db = db;
            _budgets = budgets;
            _push = push;
        }

        public async Task<List<AlertMessage>> CheckAsync(Guid userId, int year, int month)
        {
            var status = await _budgets.GetStatusAsync(userId, year, month);
            if (status.Lines.Count == 0)
                return [];

            var sent = await _db.BudgetAlerts
                .Where(a => a.UserId == userId && a.Year == year && a.Month == month)
                .ToListAsync();

            var alerts = new List<AlertMessage>();
            foreach (var line in status.Lines)
            {
                var already = sent.Where(a => a.CategoryId == line.CategoryId).Select(a => a.Threshold);
                if (AlertEvaluator.ThresholdToNotify(line.Limit, line.Spent, already) is not { } threshold)
                    continue;

                _db.BudgetAlerts.Add(new BudgetAlert { UserId = userId, CategoryId = line.CategoryId, Year = year, Month = month, Threshold = threshold });
                alerts.Add(new AlertMessage(line.Category, threshold, line.Spent, line.Limit, Describe(line, month, threshold)));
            }

            if (alerts.Count == 0)
                return alerts;

            await _db.SaveChangesAsync();

            var title = alerts.Count == 1
                ? (alerts[0].Threshold >= 100 ? "Limite estourado" : "Perto do limite")
                : $"{alerts.Count} limites pedem atenção";
            await _push.SendAsync(userId, title, string.Join("\n", alerts.Select(a => a.Text)), "/metas");

            return alerts;
        }

        /// <summary>Avisos já gerados, mais recentes primeiro, com o gasto atual da categoria no texto.</summary>
        public async Task<List<AlertView>> ListAsync(Guid userId, int year, int month)
        {
            var status = await _budgets.GetStatusAsync(userId, year, month);
            var lines = status.Lines.ToDictionary(l => l.CategoryId);

            var alerts = await (
                from a in _db.BudgetAlerts
                where a.UserId == userId && a.Year == year && a.Month == month
                join c in _db.Categories on a.CategoryId equals c.Id
                orderby a.SentAt descending
                select new { a.Id, a.CategoryId, c.Name, a.Year, a.Month, a.Threshold, a.SentAt })
                .ToListAsync();

            return alerts.Select(a => new AlertView(
                a.Id, a.CategoryId, a.Name, a.Year, a.Month, a.Threshold, a.SentAt,
                lines.TryGetValue(a.CategoryId, out var line) ? Describe(line, a.Month, a.Threshold) : $"{a.Name}: {a.Threshold}% do limite"))
                .ToList();
        }

        private static string Describe(BudgetLine line, int month, int threshold) => threshold >= 100
            ? $"{line.Category}: você passou do limite de {Money.MonthName(month)}. Gastou {Money.Format(line.Spent)} de {Money.Format(line.Limit)}."
            : $"{line.Category}: você já usou {line.Percent}% do limite de {Money.MonthName(month)} ({Money.Format(line.Spent)} de {Money.Format(line.Limit)}). Restam {Money.Format(line.Remaining)}.";
    }
}
