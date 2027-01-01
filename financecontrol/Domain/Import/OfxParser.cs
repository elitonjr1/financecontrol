using System.Globalization;
using System.Text.RegularExpressions;

namespace FinanceControl.Domain.Import;

/// <summary>
/// Leitor tolerante de OFX 1.x (SGML, tags sem fechamento) e 2.x (XML).
/// É o formato que Nubank, Itaú, Bradesco, Inter, Santander, BB e Caixa exportam.
/// </summary>
public static partial class OfxParser
{
    [GeneratedRegex(@"<STMTTRN>(.*?)(?=</STMTTRN>|<STMTTRN>|</BANKTRANLIST>|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TransactionBlock();

    public static bool LooksLikeOfx(string content) =>
        content.Contains("<OFX>", StringComparison.OrdinalIgnoreCase) ||
        content.Contains("OFXHEADER", StringComparison.OrdinalIgnoreCase);

    public static StatementParseResult Parse(string content)
    {
        if (!LooksLikeOfx(content))
            throw new StatementFormatException("O arquivo não parece ser um OFX.");

        var isCreditCard = content.Contains("<CCSTMTRS>", StringComparison.OrdinalIgnoreCase);
        var bankName = Tag(content, "ORG");
        var account = Tag(content, "ACCTID");

        var transactions = new List<ParsedTransaction>();
        foreach (Match m in TransactionBlock().Matches(content))
        {
            var block = m.Groups[1].Value;

            if (!AmountParser.TryParse(Tag(block, "TRNAMT"), out var amount))
                continue;
            if (!TryParseOfxDate(Tag(block, "DTPOSTED"), out var date))
                continue;

            var memo = Tag(block, "MEMO");
            var name = Tag(block, "NAME");
            var description = !string.IsNullOrWhiteSpace(memo) ? memo! : name ?? string.Empty;

            transactions.Add(new ParsedTransaction(date, amount, description.Trim(), Tag(block, "FITID") ?? string.Empty));
        }

        return new StatementParseResult("OFX", bankName, account, isCreditCard, transactions);
    }

    private static string? Tag(string text, string tag)
    {
        var match = Regex.Match(text, $@"<{tag}>\s*([^<\r\n]*)", RegexOptions.IgnoreCase);
        if (!match.Success)
            return null;
        var value = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value.Trim());
        return value.Length == 0 ? null : value;
    }

    internal static bool TryParseOfxDate(string? raw, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw) || raw.Length < 8)
            return false;
        return DateOnly.TryParseExact(raw[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
