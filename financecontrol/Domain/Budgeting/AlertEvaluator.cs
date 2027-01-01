namespace FinanceControl.Domain.Budgeting;

/// <summary>
/// Decide se um limite merece aviso agora. Avisa uma vez ao passar de 80% e
/// uma vez ao chegar a 100%. Se o gasto pular direto para além do limite,
/// manda só o aviso de 100%.
/// </summary>
public static class AlertEvaluator
{
    public static readonly IReadOnlyList<int> Thresholds = [80, 100];

    public static int UsagePercent(decimal limit, decimal spent)
    {
        if (spent <= 0)
            return 0;
        if (limit <= 0)
            return 100;
        return (int)Math.Floor(spent / limit * 100m);
    }

    /// <returns>O limiar a avisar (80 ou 100), ou null se não há aviso novo.</returns>
    public static int? ThresholdToNotify(decimal limit, decimal spent, IEnumerable<int> alreadySent)
    {
        var percent = UsagePercent(limit, spent);
        var sent = alreadySent.ToHashSet();

        var crossed = Thresholds.Where(t => percent >= t).ToList();
        if (crossed.Count == 0)
            return null;

        var highest = crossed.Max();
        return sent.Contains(highest) ? null : highest;
    }
}
