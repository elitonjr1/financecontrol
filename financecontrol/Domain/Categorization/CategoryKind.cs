namespace FinanceControl.Domain.Categorization;

public static class CategoryKind
{
    /// <summary>Gasto: entra no resumo e pode ganhar limite.</summary>
    public const string Expense = "Expense";
    /// <summary>Receita: salário, freelas, reembolsos.</summary>
    public const string Income = "Income";
    /// <summary>Não conta nem como gasto nem como receita (pagamento de fatura, transferência entre contas, aplicação).</summary>
    public const string Ignore = "Ignore";

    public static bool IsValid(string? kind) => kind is Expense or Income or Ignore;
}

/// <summary>
/// Quanto a categoria é essencial, de 1 (supérfluo) a 5 (essencial).
/// O planejador corta primeiro das categorias com número menor.
/// </summary>
public static class Essentiality
{
    public const int Superfluous = 1;
    public const int Low = 2;
    public const int Medium = 3;
    public const int High = 4;
    public const int Essential = 5;

    /// <summary>Fração máxima que o planejador corta de uma categoria, por nível.</summary>
    public static decimal MaxCutFraction(int level) => Math.Clamp(level, 1, 5) switch
    {
        1 => 0.80m,
        2 => 0.50m,
        3 => 0.25m,
        4 => 0.10m,
        _ => 0m,
    };
}
