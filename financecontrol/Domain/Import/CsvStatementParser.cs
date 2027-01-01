using System.Globalization;
using System.Text;

namespace FinanceControl.Domain.Import;

/// <summary>
/// Lê extratos em CSV. Reconhece os CSVs do Nubank (fatura: date,title,amount;
/// conta: Data,Valor,Identificador,Descrição) e CSVs genéricos com colunas de
/// data, valor e descrição, separados por vírgula ou ponto e vírgula.
/// </summary>
public static class CsvStatementParser
{
    private static readonly string[] DateHeaders = ["data", "date", "data lancamento", "data da compra", "dt", "data movimento"];
    private static readonly string[] AmountHeaders = ["valor", "amount", "valor r", "valor rs", "quantia", "value"];
    private static readonly string[] DescriptionHeaders = ["descricao", "title", "historico", "description", "lancamento", "estabelecimento", "detalhes", "memo"];
    private static readonly string[] IdHeaders = ["identificador", "id", "fitid"];
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "dd/MM/yy", "dd-MM-yyyy", "d/M/yyyy", "yyyy/MM/dd"];

    /// <param name="positiveIsExpense">
    /// true quando o arquivo traz gastos como valores positivos (fatura de cartão).
    /// null detecta sozinho: o CSV de fatura do Nubank (coluna "title") é tratado assim.
    /// </param>
    public static StatementParseResult Parse(string content, bool? positiveIsExpense = null)
    {
        var lines = content.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (lines.Count == 0)
            throw new StatementFormatException("O arquivo está vazio.");

        var headerIndex = lines.FindIndex(l => FindColumns(SplitLine(l, DetectSeparator(l))).IsComplete);
        if (headerIndex < 0)
            throw new StatementFormatException("Não encontrei as colunas de data, valor e descrição no CSV.");

        var separator = DetectSeparator(lines[headerIndex]);
        var headers = SplitLine(lines[headerIndex], separator);
        var cols = FindColumns(headers);

        var isNubankCard = headers.Select(Header).Contains("title");
        var invert = positiveIsExpense ?? isNubankCard;

        var transactions = new List<ParsedTransaction>();
        foreach (var line in lines.Skip(headerIndex + 1))
        {
            var fields = SplitLine(line, separator);
            if (fields.Count <= Math.Max(cols.Date, Math.Max(cols.Amount, cols.Description)))
                continue;
            if (!TryParseDate(fields[cols.Date], out var date))
                continue;
            if (!AmountParser.TryParse(fields[cols.Amount], out var amount))
                continue;

            if (invert)
                amount = -amount;

            var id = cols.Id >= 0 && cols.Id < fields.Count ? fields[cols.Id].Trim() : string.Empty;
            transactions.Add(new ParsedTransaction(date, amount, fields[cols.Description].Trim(), id));
        }

        return new StatementParseResult("CSV", isNubankCard ? "Nubank" : null, null, invert, transactions);
    }

    private static string Header(string h) => TextNormalizer.Normalize(h).ToLowerInvariant();

    private static (int Date, int Amount, int Description, int Id, bool IsComplete) FindColumns(IReadOnlyList<string> headers)
    {
        var normalized = headers.Select(Header).ToList();
        int Find(string[] names) => normalized.FindIndex(h => names.Contains(h));

        var date = Find(DateHeaders);
        var amount = Find(AmountHeaders);
        var description = Find(DescriptionHeaders);
        var id = Find(IdHeaders);
        return (date, amount, description, id, date >= 0 && amount >= 0 && description >= 0);
    }

    private static char DetectSeparator(string line) =>
        line.Count(c => c == ';') > line.Count(c => c == ',') ? ';' : ',';

    private static bool TryParseDate(string raw, out DateOnly date) =>
        DateOnly.TryParseExact(raw.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    internal static List<string> SplitLine(string line, char separator)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == separator && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}
