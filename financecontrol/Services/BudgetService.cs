using FinanceControl.Data;
using FinanceControl.Domain;
using FinanceControl.Domain.Budgeting;
using FinanceControl.Domain.Categorization;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    public sealed record BudgetLine(
        Guid CategoryId,
        string Category,
        int Essentiality,
        decimal Baseline,
        decimal Limit,
        decimal Spent,
        decimal Remaining,
        int Percent,
        string Status,
        bool IsManual);

    public sealed record BudgetStatus(
        int Year,
        int Month,
        decimal? SavingsGoal,
        decimal TotalLimit,
        decimal TotalSpent,
        IReadOnlyList<BudgetLine> Lines);

    public sealed record GenerateResult(BudgetPlan Plan, IReadOnlyList<string> MonthsUsed, string Message);

    public class BudgetService
    {
        private readonly FinancasDbContext _db;
        private readonly ReportService _reports;
        private readonly CategoryService _categories;

        public BudgetService(FinancasDbContext db, ReportService reports, CategoryService categories)
        {
            _db = db;
            _reports = reports;
            _categories = categories;
        }

        public Task<SavingsGoal?> GetGoalAsync(Guid userId) =>
            _db.SavingsGoals.FirstOrDefaultAsync(g => g.UserId == userId);

        public async Task<SavingsGoal> SetGoalAsync(Guid userId, decimal monthlyAmount, decimal? monthlyIncome, int? historyMonths, bool keepIncome = false)
        {
            var goal = await GetGoalAsync(userId);
            if (goal is null)
            {
                goal = new SavingsGoal { UserId = userId };
                _db.SavingsGoals.Add(goal);
            }

            goal.MonthlyAmount = monthlyAmount;
            if (!keepIncome)
                goal.MonthlyIncome = monthlyIncome;
            if (historyMonths is not null)
                goal.HistoryMonths = Math.Clamp(historyMonths.Value, 1, 12);

            await _db.SaveChangesAsync();
            return goal;
        }

        /// <summary>
        /// Recalcula os limites do mês a partir da média dos meses anteriores que têm
        /// lançamentos. Limites manuais do mês são mantidos.
        /// </summary>
        public async Task<GenerateResult> GenerateAsync(Guid userId, int year, int month)
        {
            var goal = await GetGoalAsync(userId)
                ?? throw new InvalidOperationException("Defina primeiro a meta de economia (PUT /api/budgets/goal ou /meta no Telegram).");

            var categories = await _categories.EnsureDefaultsAsync(userId);

            var (fromYear, fromMonth) = AppClock.AddMonths(year, month, -goal.HistoryMonths);
            var (start, _) = AppClock.MonthRange(fromYear, fromMonth);
            var (end, _) = AppClock.MonthRange(year, month);
            var entries = await _reports.LoadAsync(userId, start, end);

            var monthsWithData = entries.Select(e => (e.Year, e.Month)).Distinct().OrderBy(m => m).ToList();
            if (monthsWithData.Count == 0)
                throw new InvalidOperationException("Ainda não há lançamentos nos meses anteriores. Importe pelo menos um mês de extrato ou fatura.");

            var existing = await _db.CategoryBudgets
                .Where(b => b.UserId == userId && b.Year == year && b.Month == month)
                .ToListAsync();
            var manual = existing.Where(b => b.IsManual).ToDictionary(b => b.CategoryId);

            var expenseCategories = categories.Where(c => c.Kind == CategoryKind.Expense).ToList();
            var histories = new List<(Category Category, CategoryHistory History)>();
            foreach (var category in expenseCategories)
            {
                var perMonth = monthsWithData
                    .Select(m => Math.Max(0m, -entries
                        .Where(e => e.CategoryId == category.Id && e.Year == m.Year && e.Month == m.Month)
                        .Sum(e => e.SignedAmount)))
                    .ToList();

                decimal? fixedLimit = manual.TryGetValue(category.Id, out var manualBudget) ? manualBudget.Limit : null;
                if (perMonth.All(v => v == 0) && fixedLimit is null)
                    continue;

                histories.Add((category, new CategoryHistory(category.Name, category.Essentiality, perMonth, fixedLimit)));
            }

            var income = goal.MonthlyIncome ?? Math.Round(monthsWithData
                .Select(m => Math.Max(0m, entries.Where(e => e.Kind == CategoryKind.Income && e.Year == m.Year && e.Month == m.Month).Sum(e => e.SignedAmount)))
                .Average(), 2);

            var plan = BudgetPlanner.Plan(income, goal.MonthlyAmount, histories.Select(h => h.History).ToList());

            _db.CategoryBudgets.RemoveRange(existing.Where(b => !b.IsManual));
            foreach (var (category, _) in histories)
            {
                var line = plan.Categories.Single(c => c.Name == category.Name);
                if (manual.TryGetValue(category.Id, out var kept))
                {
                    kept.Baseline = line.Baseline;
                    continue;
                }
                _db.CategoryBudgets.Add(new CategoryBudget
                {
                    UserId = userId,
                    CategoryId = category.Id,
                    Year = year,
                    Month = month,
                    Baseline = line.Baseline,
                    Limit = line.Limit,
                });
            }
            await _db.SaveChangesAsync();

            var monthsUsed = monthsWithData.Select(m => $"{m.Year}-{m.Month:00}").ToList();
            var message = plan.GoalReachable
                ? $"Para guardar {Money.Format(goal.MonthlyAmount)} em {Money.MonthName(month)}, o plano corta {Money.Format(plan.BaselineSpending - plan.PlannedSpending)} do seu gasto médio."
                : $"Mesmo cortando o máximo razoável, faltam {Money.Format(plan.Shortfall)} para a meta de {Money.Format(goal.MonthlyAmount)}. Os limites ficaram no corte máximo.";
            if (income <= 0)
                message += " Não encontrei receitas no histórico; informe sua renda mensal na meta para o cálculo fechar.";

            return new GenerateResult(plan, monthsUsed, message);
        }

        /// <summary>Gera os limites do mês se ainda não existem e há meta definida. Usado pela importação e pelo Telegram.</summary>
        public async Task EnsureBudgetsAsync(Guid userId, int year, int month)
        {
            if (await GetGoalAsync(userId) is null)
                return;
            if (await _db.CategoryBudgets.AnyAsync(b => b.UserId == userId && b.Year == year && b.Month == month && !b.IsManual))
                return;

            try
            {
                await GenerateAsync(userId, year, month);
            }
            catch (InvalidOperationException)
            {
                // Sem histórico ainda: os limites nascem na próxima importação.
            }
        }

        public async Task<CategoryBudget> SetManualLimitAsync(Guid userId, Guid categoryId, int year, int month, decimal limit)
        {
            var budget = await _db.CategoryBudgets.FirstOrDefaultAsync(b =>
                b.UserId == userId && b.CategoryId == categoryId && b.Year == year && b.Month == month);

            if (budget is null)
            {
                budget = new CategoryBudget { UserId = userId, CategoryId = categoryId, Year = year, Month = month };
                _db.CategoryBudgets.Add(budget);
            }

            budget.Limit = Math.Max(0, limit);
            budget.IsManual = true;
            await _db.SaveChangesAsync();
            return budget;
        }

        public async Task<bool> ClearManualLimitAsync(Guid userId, Guid categoryId, int year, int month)
        {
            var budget = await _db.CategoryBudgets.FirstOrDefaultAsync(b =>
                b.UserId == userId && b.CategoryId == categoryId && b.Year == year && b.Month == month && b.IsManual);
            if (budget is null)
                return false;

            _db.CategoryBudgets.Remove(budget);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<BudgetStatus> GetStatusAsync(Guid userId, int year, int month)
        {
            var budgets = await (
                from b in _db.CategoryBudgets
                where b.UserId == userId && b.Year == year && b.Month == month
                join c in _db.Categories on b.CategoryId equals c.Id
                select new { Budget = b, c.Name, c.Essentiality })
                .ToListAsync();

            var (start, end) = AppClock.MonthRange(year, month);
            var entries = await _reports.LoadAsync(userId, start, end);
            var goal = await GetGoalAsync(userId);

            var lines = budgets.Select(b =>
            {
                var spent = Math.Max(0m, -entries.Where(e => e.CategoryId == b.Budget.CategoryId).Sum(e => e.SignedAmount));
                var percent = AlertEvaluator.UsagePercent(b.Budget.Limit, spent);
                var status = percent >= 100 ? "estourou" : percent >= 80 ? "perto" : "ok";
                return new BudgetLine(b.Budget.CategoryId, b.Name, b.Essentiality, b.Budget.Baseline, b.Budget.Limit, spent, b.Budget.Limit - spent, percent, status, b.Budget.IsManual);
            })
            .OrderByDescending(l => l.Percent)
            .ToList();

            return new BudgetStatus(year, month, goal?.MonthlyAmount, lines.Sum(l => l.Limit), lines.Sum(l => l.Spent), lines);
        }
    }
}
