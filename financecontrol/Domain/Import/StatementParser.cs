using System.Security.Cryptography;
using System.Text;

namespace FinanceControl.Domain.Import;

/// <summary>
/// Ponto de entrada da importação: descobre o formato, decodifica o texto e
/// garante que todo lançamento tenha um identificador estável, para que
/// importar o mesmo arquivo duas vezes não duplique nada.
/// </summary>
public static class StatementParser
{
    public static StatementParseResult Parse(string fileName, byte[] bytes, bool? positiveIsExpense = null)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (extension == ".pdf" || (bytes.Length > 4 && bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F'))
            throw new StatementFormatException("PDF ainda não é suportado. Exporte o extrato ou a fatura em OFX ou CSV no app do banco.");

        var content = Decode(bytes);

        var result = extension is ".ofx" or ".qfx" || OfxParser.LooksLikeOfx(content)
            ? OfxParser.Parse(content)
            : CsvStatementParser.Parse(content, positiveIsExpense);

        return result with { Transactions = EnsureExternalIds(result.Transactions) };
    }

    /// <summary>UTF-8 quando válido; senão Latin-1, que é como muitos bancos exportam OFX.</summary>
    public static string Decode(byte[] bytes)
    {
        try
        {
            var text = new UTF8Encoding(false, true).GetString(bytes);
            return text.TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>
    /// Lançamentos sem identificador do banco ganham um hash de data, valor e
    /// descrição. Lançamentos idênticos no mesmo arquivo (dois cafés iguais no
    /// mesmo dia) recebem um contador para não serem tratados como duplicados.
    /// </summary>
    public static IReadOnlyList<ParsedTransaction> EnsureExternalIds(IReadOnlyList<ParsedTransaction> transactions)
    {
        var seen = new Dictionary<string, int>();
        var usedIds = new HashSet<string>();
        var result = new List<ParsedTransaction>(transactions.Count);

        foreach (var t in transactions)
        {
            var id = t.ExternalId;
            if (string.IsNullOrWhiteSpace(id) || !usedIds.Add(id))
            {
                var key = $"{t.Date:yyyy-MM-dd}|{t.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{TextNormalizer.Normalize(t.Description)}";
                seen[key] = seen.TryGetValue(key, out var n) ? n + 1 : 0;
                id = "h:" + Hash($"{key}|{seen[key]}");
                usedIds.Add(id);
            }
            result.Add(t with { ExternalId = id });
        }

        return result;
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32].ToLowerInvariant();
}
