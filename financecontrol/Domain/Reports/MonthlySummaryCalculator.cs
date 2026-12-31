using FinanceControl.Domain.Categorization;

namespace FinanceControl.Domain.Reports;

/// <param name="SignedAmount">Negativo para saída, positivo para entrada.</param>
public sealed record SummaryItem(string Category, string Kind, decimal SignedAmount);

public sealed record CategoryTotal(string Category, string Kind, decimal Total, int Count, decimal PercentOfExpenses);

public sealed record MonthlySummary(
    decimal Income,
    decimal Expenses,
    decimal Savings,
    decimal SavingsRate,
    decimal Ignored,
    IReadOnlyList<CategoryTotal> Categories);

/// <summary>
/// Soma um mês. Gastos são líquidos por categoria: um estorno na categoria Jogos
/// abate o gasto de Jogos. Categorias do tipo Ignore (fatura, investimentos)
/// ficam fora das contas para não contar o mesmo dinheiro duas vezes.
/// </summary>
public static class MonthlySummaryCalculator
{
    public static MonthlySummary Calculate(IEnumerable<SummaryItem> items)
    {
        var groups = items
            .GroupBy(i => (i.Category, i.Kind))
            .Select(g => (g.Key.Category, g.Key.Kind, Net: g.Sum(i => i.SignedAmount), Count: g.Count()))
            .ToList();

        var expenseGroups = groups.Where(g => g.Kind == CategoryKind.Expense).ToList();
        var incomeGroups = groups.Where(g => g.Kind == CategoryKind.Income).ToList();

        var expenses = expenseGroups.Sum(g => Math.Max(0m, -g.Net));
        var income = incomeGroups.Sum(g => Math.Max(0m, g.Net));
        var ignored = groups.Where(g => g.Kind == CategoryKind.Ignore).Sum(g => Math.Abs(g.Net));
        var savings = income - expenses;

        var categories = groups
            .Where(g => g.Kind != CategoryKind.Ignore)
            .Select(g =>
            {
                var total = g.Kind == CategoryKind.Expense ? Math.Max(0m, -g.Net) : Math.Max(0m, g.Net);
                var percent = g.Kind == CategoryKind.Expense && expenses > 0 ? Math.Round(total / expenses * 100m, 1) : 0m;
                return new CategoryTotal(g.Category, g.Kind, total, g.Count, percent);
            })
            .OrderBy(c => c.Kind == CategoryKind.Income ? 1 : 0)
            .ThenByDescending(c => c.Total)
            .ToList();

        return new MonthlySummary(
            income,
            expenses,
            savings,
            income > 0 ? Math.Round(savings / income * 100m, 1) : 0m,
            ignored,
            categories);
    }
}
