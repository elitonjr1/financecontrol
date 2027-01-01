using System.Globalization;
using System.Text.RegularExpressions;

namespace FinanceControl.Domain.Import;

/// <summary>Lê valores no formato americano (1,234.56) ou brasileiro (1.234,56).</summary>
public static partial class AmountParser
{
    [GeneratedRegex(@"^-?\d{1,3}(\.\d{3})+$")]
    private static partial Regex DotThousandsOnly();

    public static bool TryParse(string? raw, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var s = raw.Trim().Replace("R$", "", StringComparison.OrdinalIgnoreCase).Replace(" ", "").Replace("\u00A0", "");

        var negative = false;
        if (s.StartsWith('(') && s.EndsWith(')'))
        {
            negative = true;
            s = s[1..^1];
        }
        if (s.EndsWith('-'))
        {
            negative = true;
            s = s[..^1];
        }
        if (s.StartsWith('+'))
            s = s[1..];

        var lastComma = s.LastIndexOf(',');
        var lastDot = s.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
        {
            // O separador que aparece por último é o decimal.
            s = lastComma > lastDot
                ? s.Replace(".", "").Replace(',', '.')
                : s.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            s = s.Replace(',', '.');
        }
        else if (lastDot >= 0 && DotThousandsOnly().IsMatch(s))
        {
            s = s.Replace(".", "");
        }

        if (!decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value))
            return false;

        if (negative)
            value = -Math.Abs(value);
        return true;
    }
}
