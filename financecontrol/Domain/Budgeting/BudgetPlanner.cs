using FinanceControl.Domain.Categorization;

namespace FinanceControl.Domain.Budgeting;

/// <param name="Name">Nome da categoria de gasto.</param>
/// <param name="Essentiality">1 (supérfluo) a 5 (essencial).</param>
/// <param name="MonthlySpending">Gasto líquido de cada mês do histórico usado (um valor por mês, zero quando não houve gasto).</param>
/// <param name="FixedLimit">Limite definido à mão pelo usuário; o planejador respeita e não mexe.</param>
public sealed record CategoryHistory(string Name, int Essentiality, IReadOnlyList<decimal> MonthlySpending, decimal? FixedLimit = null);

public sealed record CategoryPlan(string Name, int Essentiality, decimal Baseline, decimal Limit, bool IsFixed)
{
    public decimal Cut => Baseline - Limit;
}

public sealed record BudgetPlan(
    decimal MonthlyIncome,
    decimal SavingsGoal,
    decimal BaselineSpending,
    decimal ProjectedSavingsWithoutCuts,
    decimal PlannedSpending,
    decimal PlannedSavings,
    bool GoalReachable,
    decimal Shortfall,
    IReadOnlyList<CategoryPlan> Categories);

/// <summary>
/// Gera os limites mensais por categoria a partir do gasto médio e da meta de economia.
///
/// 1. A base de cada categoria é a média de gasto dos meses do histórico.
/// 2. Economia sem cortes = renda − soma das bases. Se já atinge a meta, o limite é a própria base.
/// 3. Se falta dinheiro, corta por ordem de essencialidade: primeiro as supérfluas (nível 1),
///    depois nível 2, e assim por diante. Dentro de um nível o corte é proporcional ao gasto.
///    Cada nível tem um corte máximo (80%, 50%, 25%, 10% e 0% da base), para o plano continuar realista.
/// 4. Se nem cortando o máximo a meta fecha, o plano diz quanto falta (Shortfall).
///
/// Os limites são arredondados para baixo em reais inteiros, então a economia planejada
/// fica igual ou um pouco acima da meta.
/// </summary>
public static class BudgetPlanner
{
    public static BudgetPlan Plan(decimal monthlyIncome, decimal savingsGoal, IReadOnlyList<CategoryHistory> categories)
    {
        if (savingsGoal < 0)
            throw new ArgumentOutOfRangeException(nameof(savingsGoal), "A meta de economia não pode ser negativa.");

        var baselines = categories
            .Select(c => (Category: c, Baseline: c.MonthlySpending.Count == 0 ? 0m : Math.Max(0m, Math.Round(c.MonthlySpending.Average(), 2))))
            .ToList();

        var baselineTotal = baselines.Sum(b => b.Baseline);
        var projectedSavings = monthlyIncome - baselineTotal;

        var limits = baselines.ToDictionary(b => b.Category.Name, b => b.Category.FixedLimit ?? b.Baseline);

        // Quanto ainda falta cortar depois de respeitar os limites manuais.
        var remaining = savingsGoal - (monthlyIncome - limits.Values.Sum());

        if (remaining > 0)
        {
            var adjustable = baselines.Where(b => b.Category.FixedLimit is null && b.Baseline > 0).ToList();

            foreach (var tier in adjustable.GroupBy(b => Math.Clamp(b.Category.Essentiality, 1, 5)).OrderBy(g => g.Key))
            {
                var fraction = Essentiality.MaxCutFraction(tier.Key);
                if (fraction <= 0)
                    continue;

                var tierMaxCut = tier.Sum(b => b.Baseline * fraction);
                if (tierMaxCut <= 0)
                    continue;

                var share = Math.Min(1m, remaining / tierMaxCut);
                foreach (var b in tier)
                    limits[b.Category.Name] = b.Baseline - b.Baseline * fraction * share;

                remaining -= Math.Min(remaining, tierMaxCut);
                if (remaining <= 0)
                    break;
            }
        }

        var plans = baselines
            .Select(b =>
            {
                var limit = Math.Max(0m, Math.Floor(limits[b.Category.Name]));
                return new CategoryPlan(b.Category.Name, b.Category.Essentiality, b.Baseline, limit, b.Category.FixedLimit is not null);
            })
            .OrderBy(p => p.Essentiality)
            .ThenByDescending(p => p.Baseline)
            .ToList();

        var plannedSpending = plans.Sum(p => p.Limit);
        var plannedSavings = monthlyIncome - plannedSpending;
        var shortfall = Math.Max(0m, Math.Round(savingsGoal - plannedSavings, 2));

        return new BudgetPlan(
            monthlyIncome,
            savingsGoal,
            baselineTotal,
            projectedSavings,
            plannedSpending,
            plannedSavings,
            shortfall == 0,
            shortfall,
            plans);
    }
}
