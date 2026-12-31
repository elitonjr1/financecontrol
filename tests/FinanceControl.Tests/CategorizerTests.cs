using FinanceControl.Domain.Categorization;

namespace FinanceControl.Tests;

public class CategorizerTests
{
    private readonly Categorizer _defaults = new(DefaultCategories.Rules);

    [Theory]
    [InlineData("Ifd*Pizzaria Sao Joao", "Delivery")]
    [InlineData("IFOOD *RESTAURANTE", "Delivery")]
    [InlineData("Uber *Eats Pending", "Delivery")]
    [InlineData("UBER *TRIP HELP.UBER.COM", "Transporte")]
    [InlineData("Steam Purchase", "Jogos")]
    [InlineData("PlayStation Network", "Jogos")]
    [InlineData("Mercado Livre*Loja", "Compras")]
    [InlineData("Mercadolivre*3produtos", "Compras")]
    [InlineData("Supermercado Extra", "Mercado")]
    [InlineData("Mercado Pago*Fulano", "Outros")]
    [InlineData("Netflix.Com", "Assinaturas e apps")]
    [InlineData("Drogasil 1234", "Saúde")]
    [InlineData("Pagamento recebido", "Transferências e fatura")]
    [InlineData("Aplicação RDB", "Investimentos")]
    [InlineData("Farmácia São Paulo", "Saúde")]
    public void Default_rules_categorize_common_brazilian_descriptions(string description, string expected)
    {
        Assert.Equal(expected, _defaults.Categorize(description));
    }

    [Fact]
    public void Unknown_description_returns_null()
    {
        Assert.Null(_defaults.Categorize("Loja do Bairro LTDA"));
    }

    [Fact]
    public void Pattern_must_match_whole_words()
    {
        var categorizer = new Categorizer([new CategoryRuleDefinition("BAR", "Restaurantes")]);

        Assert.Equal("Restaurantes", categorizer.Categorize("Bar do Zé"));
        Assert.Null(categorizer.Categorize("Barbearia Corte Fino"));
    }

    [Fact]
    public void Higher_priority_user_rule_beats_default_rule()
    {
        var categorizer = new Categorizer(
        [
            new CategoryRuleDefinition("APPLE COM BILL", "Assinaturas e apps"),
            new CategoryRuleDefinition("APPLE COM BILL", "Jogos", Priority: 100),
        ]);

        Assert.Equal("Jogos", categorizer.Categorize("APPLE.COM/BILL"));
    }

    [Theory]
    [InlineData("IFD*PIZZARIA DO ZE 12 03 PARCELA 1/3", "IFD PIZZARIA DO ZE")]
    [InlineData("Lojas Renner - Parcela 2/5", "LOJAS RENNER")]
    [InlineData("Pix 123456 Academia Corpo Saudavel Ltda", "PIX ACADEMIA CORPO SAUDAVEL")]
    public void Suggested_pattern_drops_numbers_and_installments(string description, string expected)
    {
        Assert.Equal(expected, Categorizer.SuggestPattern(description));
    }
}
