using System.Text.RegularExpressions;

namespace FinanceControl.Domain.Categorization;

public sealed record CategoryRuleDefinition(string Pattern, string CategoryName, int Priority = 0);

/// <summary>
/// Decide a categoria de um lançamento pela descrição. Uma regra casa quando o
/// padrão aparece como palavra inteira (ou sequência de palavras) na descrição
/// normalizada. Vence a regra de maior prioridade; empate, a de padrão mais longo,
/// para que "UBER EATS" ganhe de "UBER" e "MERCADO LIVRE" ganhe de "MERCADO".
/// </summary>
public sealed class Categorizer
{
    private readonly List<(Regex Regex, CategoryRuleDefinition Rule, int Length)> _rules;

    public Categorizer(IEnumerable<CategoryRuleDefinition> rules)
    {
        _rules = rules
            .Select(r => (Rule: r, Normalized: TextNormalizer.Normalize(r.Pattern)))
            .Where(x => x.Normalized.Length > 0)
            .Select(x => (
                new Regex($@"(^|\s){Regex.Escape(x.Normalized)}(\s|$)", RegexOptions.Compiled | RegexOptions.CultureInvariant),
                x.Rule,
                x.Normalized.Length))
            .OrderByDescending(x => x.Rule.Priority)
            .ThenByDescending(x => x.Item3)
            .ToList();
    }

    /// <returns>O nome da categoria, ou null quando nenhuma regra casa.</returns>
    public string? Categorize(string description)
    {
        var normalized = TextNormalizer.Normalize(description);
        if (normalized.Length == 0)
            return null;

        foreach (var (regex, rule, _) in _rules)
        {
            if (regex.IsMatch(normalized))
                return rule.CategoryName;
        }

        return null;
    }

    /// <summary>
    /// Sugere um padrão de regra a partir da descrição de um lançamento que o
    /// usuário corrigiu: tira números, datas e marcadores de parcela, e fica com
    /// as primeiras palavras. "IFD*PIZZARIA DO ZE 12/03 PARCELA 1/3" vira "IFD PIZZARIA DO ZE".
    /// </summary>
    public static string SuggestPattern(string description)
    {
        var words = TextNormalizer.Normalize(description)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .TakeWhile(w => w != "PARCELA")
            .Where(w => !w.All(char.IsDigit))
            .Take(4)
            .ToList();

        return string.Join(' ', words);
    }
}
