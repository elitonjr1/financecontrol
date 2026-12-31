using System.Globalization;

namespace FinanceControl.Domain;

/// <summary>Formata valores em reais sem depender da cultura instalada no servidor.</summary>
public static class Money
{
    private static readonly NumberFormatInfo PtBr = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = [3],
        NegativeSign = "-",
    };

    public static string Format(decimal value) =>
        "R$ " + Math.Round(value, 2).ToString("#,##0.00", PtBr);

    public static string MonthName(int month) => month switch
    {
        1 => "janeiro", 2 => "fevereiro", 3 => "março", 4 => "abril", 5 => "maio", 6 => "junho",
        7 => "julho", 8 => "agosto", 9 => "setembro", 10 => "outubro", 11 => "novembro", 12 => "dezembro",
        _ => month.ToString(CultureInfo.InvariantCulture),
    };
}
