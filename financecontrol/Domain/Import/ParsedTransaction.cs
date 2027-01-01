namespace FinanceControl.Domain.Import;

/// <summary>
/// Um lançamento lido de um extrato. Amount vem com sinal: negativo é dinheiro
/// saindo (gasto), positivo é dinheiro entrando (receita, estorno).
/// </summary>
public sealed record ParsedTransaction(DateOnly Date, decimal Amount, string Description, string ExternalId);

public sealed record StatementParseResult(
    string Format,
    string? BankName,
    string? AccountNumber,
    bool IsCreditCard,
    IReadOnlyList<ParsedTransaction> Transactions);

public sealed class StatementFormatException(string message) : Exception(message);
