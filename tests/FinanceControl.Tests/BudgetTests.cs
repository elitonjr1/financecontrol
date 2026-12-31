using FinanceControl.Domain.Budgeting;
using FinanceControl.Domain.Categorization;
using FinanceControl.Domain.Reports;

namespace FinanceControl.Tests;

public class BudgetTests
{
    private static CategoryHistory Cat(string name, int essentiality, params decimal[] months) =>
        new(name, essentiality, months);

    [Fact]
    public void No_cuts_when_goal_already_fits()
    {
        var plan = BudgetPlanner.Plan(10_000m, 1_000m,
        [
            Cat("Moradia", Essentiality.Essential, 3000, 3000, 3000),
            Cat("Jogos", Essentiality.Superfluous, 500, 700, 600),
        ]);

        Assert.True(plan.GoalReachable);
        Assert.Equal(6_400m, plan.ProjectedSavingsWithoutCuts);
        Assert.All(plan.Categories, c => Assert.Equal(c.Baseline, c.Limit));
    }

    [Fact]
    public void Cuts_least_essential_first_and_proportionally()
    {
        // Renda 8000, gasto 8000: para guardar 1000, corta 1000.
        // Supérfluos (Jogos 3000, Lazer 1000) aguentam até 80% = 3200, então só eles são cortados,
        // na proporção do gasto: Jogos 750, Lazer 250.
        var plan = BudgetPlanner.Plan(8_000m, 1_000m,
        [
            Cat("Moradia", Essentiality.Essential, 2000),
            Cat("Delivery", Essentiality.Low, 2000),
            Cat("Jogos", Essentiality.Superfluous, 3000),
            Cat("Lazer", Essentiality.Superfluous, 1000),
        ]);

        Assert.True(plan.GoalReachable);
        Assert.Equal(2250m, Limit(plan, "Jogos"));
        Assert.Equal(750m, Limit(plan, "Lazer"));
        Assert.Equal(2000m, Limit(plan, "Delivery"));
        Assert.Equal(2000m, Limit(plan, "Moradia"));
        Assert.True(plan.PlannedSavings >= 1_000m);
    }

    [Fact]
    public void Moves_to_next_tier_when_superfluous_is_not_enough()
    {
        // Jogos corta no máximo 80% de 1000 = 800. Faltam 200, que saem de Delivery (nível 2).
        var plan = BudgetPlanner.Plan(5_000m, 1_000m,
        [
            Cat("Moradia", Essentiality.Essential, 2000),
            Cat("Delivery", Essentiality.Low, 2000),
            Cat("Jogos", Essentiality.Superfluous, 1000),
        ]);

        Assert.True(plan.GoalReachable);
        Assert.Equal(200m, Limit(plan, "Jogos"));
        Assert.Equal(1800m, Limit(plan, "Delivery"));
        Assert.Equal(2000m, Limit(plan, "Moradia"));
    }

    [Fact]
    public void Reports_shortfall_when_goal_is_out_of_reach_and_never_cuts_essentials()
    {
        var plan = BudgetPlanner.Plan(3_000m, 2_000m,
        [
            Cat("Moradia", Essentiality.Essential, 2500),
            Cat("Jogos", Essentiality.Superfluous, 500),
        ]);

        Assert.False(plan.GoalReachable);
        Assert.Equal(2500m, Limit(plan, "Moradia"));
        Assert.Equal(100m, Limit(plan, "Jogos"));
        Assert.Equal(1_600m, plan.Shortfall);
    }

    [Fact]
    public void Manual_limit_is_kept_and_counts_toward_the_goal()
    {
        // O usuário fixou Delivery em 1000 (cortou 1000 por conta própria), então a meta de 1000 já fecha.
        var plan = BudgetPlanner.Plan(5_000m, 1_000m,
        [
            new CategoryHistory("Delivery", Essentiality.Low, [2000m], FixedLimit: 1000m),
            Cat("Jogos", Essentiality.Superfluous, 1000),
            Cat("Moradia", Essentiality.Essential, 2000),
        ]);

        Assert.True(plan.GoalReachable);
        Assert.Equal(1000m, Limit(plan, "Delivery"));
        Assert.Equal(1000m, Limit(plan, "Jogos"));
        Assert.True(plan.Categories.Single(c => c.Name == "Delivery").IsFixed);
    }

    [Fact]
    public void Baseline_is_the_average_of_the_history()
    {
        var plan = BudgetPlanner.Plan(10_000m, 0m, [Cat("Jogos", Essentiality.Superfluous, 3000, 0, 1500)]);
        Assert.Equal(1500m, plan.Categories[0].Baseline);
    }

    [Theory]
    [InlineData(1000, 700, new int[0], null)]
    [InlineData(1000, 800, new int[0], 80)]
    [InlineData(1000, 850, new[] { 80 }, null)]
    [InlineData(1000, 1000, new[] { 80 }, 100)]
    [InlineData(1000, 1300, new int[0], 100)]
    [InlineData(1000, 1300, new[] { 100 }, null)]
    [InlineData(0, 10, new int[0], 100)]
    public void Alerts_fire_once_per_threshold(int limit, int spent, int[] alreadySent, int? expected)
    {
        Assert.Equal(expected, AlertEvaluator.ThresholdToNotify(limit, spent, alreadySent));
    }

    [Fact]
    public void Monthly_summary_nets_refunds_and_ignores_transfers()
    {
        var summary = MonthlySummaryCalculator.Calculate(
        [
            new SummaryItem("Salário", CategoryKind.Income, 8000m),
            new SummaryItem("Jogos", CategoryKind.Expense, -300m),
            new SummaryItem("Jogos", CategoryKind.Expense, 100m),
            new SummaryItem("Delivery", CategoryKind.Expense, -600m),
            new SummaryItem("Transferências e fatura", CategoryKind.Ignore, -2500m),
            new SummaryItem("Transferências e fatura", CategoryKind.Ignore, 2500m),
        ]);

        Assert.Equal(8000m, summary.Income);
        Assert.Equal(800m, summary.Expenses);
        Assert.Equal(7200m, summary.Savings);
        Assert.Equal(90m, summary.SavingsRate);
        Assert.Equal("Delivery", summary.Categories[0].Category);
        Assert.Equal(200m, summary.Categories.Single(c => c.Category == "Jogos").Total);
        Assert.DoesNotContain(summary.Categories, c => c.Kind == CategoryKind.Ignore);
    }

    private static decimal Limit(BudgetPlan plan, string name) => plan.Categories.Single(c => c.Name == name).Limit;
}

public class MoneyTests
{
    [Theory]
    [InlineData(1234.5, "R$ 1.234,50")]
    [InlineData(0, "R$ 0,00")]
    [InlineData(-89.9, "R$ -89,90")]
    [InlineData(1000000, "R$ 1.000.000,00")]
    public void Formats_brazilian_currency(double value, string expected)
    {
        Assert.Equal(expected, FinanceControl.Domain.Money.Format((decimal)value));
    }
}
