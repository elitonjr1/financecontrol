using FinanceControl.Data;
using FinanceControl.Domain;
using FinanceControl.Domain.Budgeting;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    public sealed record AlertMessage(string Category, int Threshold, decimal Spent, decimal Limit, string Text);

    /// <summary>
    /// Depois de cada importação, compara o gasto do mês atual com os limites e
    /// avisa uma vez aos 80% e uma vez aos 100% de cada categoria.
    /// </summary>
    public class BudgetAlertService
    {
        private readonly FinancasDbContext _db;
        private readonly BudgetService _budgets;
        private readonly TelegramClient _telegram;

        public BudgetAlertService(FinancasDbContext db, BudgetService budgets, TelegramClient telegram)
        {
            _db = db;
            _budgets = budgets;
            _telegram = telegram;
        }

        public async Task<List<AlertMessage>> CheckAsync(Guid userId, int year, int month, bool sendTelegram)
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

            if (sendTelegram)
            {
                var chatId = await _db.Users.Where(u => u.Id == userId).Select(u => u.TelegramChatId).FirstOrDefaultAsync();
                if (chatId is not null)
                    await _telegram.SendMessageAsync(chatId.Value, string.Join("\n\n", alerts.Select(a => a.Text)));
            }

            return alerts;
        }

        private static string Describe(BudgetLine line, int month, int threshold) => threshold >= 100
            ? $"🚫 {line.Category}: você passou do limite de {Money.MonthName(month)}. Gastou {Money.Format(line.Spent)} de {Money.Format(line.Limit)}."
            : $"⚠️ {line.Category}: você já usou {line.Percent}% do limite de {Money.MonthName(month)} ({Money.Format(line.Spent)} de {Money.Format(line.Limit)}). Restam {Money.Format(line.Remaining)}.";
    }
}
