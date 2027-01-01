using System.Text;
using FinanceControl.Domain.Import;

namespace FinanceControl.Tests;

public class ImportTests
{
    private const string NubankCardOfx = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        CHARSET:1252

        <OFX>
        <SIGNONMSGSRSV1><SONRS><STATUS><CODE>0<SEVERITY>INFO</STATUS><DTSERVER>20261205000000[-3:BRT]<LANGUAGE>POR
        <FI><ORG>NU PAGAMENTOS S.A.<FID>260</FI></SONRS></SIGNONMSGSRSV1>
        <CREDITCARDMSGSRSV1><CCSTMTTRNRS><CCSTMTRS><CURDEF>BRL<CCACCTFROM><ACCTID>abc-123</CCACCTFROM>
        <BANKTRANLIST>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261203000000[-3:BRT]
        <TRNAMT>-89.90
        <FITID>6750a1
        <MEMO>Ifd*Pizzaria Sao Joao
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261204
        <TRNAMT>-1.234,56
        <FITID>6750a2
        <MEMO>Steam Purchase
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261210
        <TRNAMT>2500.00
        <FITID>6750a3
        <MEMO>Pagamento recebido
        </STMTTRN>
        </BANKTRANLIST>
        </CCSTMTRS></CCSTMTTRNRS></CREDITCARDMSGSRSV1>
        </OFX>
        """;

    [Fact]
    public void Ofx_sgml_reads_transactions_bank_and_card_flag()
    {
        var result = StatementParser.Parse("fatura.ofx", Encoding.UTF8.GetBytes(NubankCardOfx));

        Assert.Equal("OFX", result.Format);
        Assert.Equal("NU PAGAMENTOS S.A.", result.BankName);
        Assert.Equal("abc-123", result.AccountNumber);
        Assert.True(result.IsCreditCard);
        Assert.Equal(3, result.Transactions.Count);

        var pizza = result.Transactions[0];
        Assert.Equal(new DateOnly(2026, 12, 3), pizza.Date);
        Assert.Equal(-89.90m, pizza.Amount);
        Assert.Equal("Ifd*Pizzaria Sao Joao", pizza.Description);
        Assert.Equal("6750a1", pizza.ExternalId);

        Assert.Equal(-1234.56m, result.Transactions[1].Amount);
        Assert.Equal(2500m, result.Transactions[2].Amount);
    }

    [Fact]
    public void Ofx_xml_with_closing_tags_is_read()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKACCTFROM><ACCTID>999</ACCTID></BANKACCTFROM>
            <BANKTRANLIST>
            <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261115120000</DTPOSTED><TRNAMT>-45.00</TRNAMT><FITID>X1</FITID><NAME>UBER TRIP</NAME></STMTTRN>
            <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20261105</DTPOSTED><TRNAMT>8000.00</TRNAMT><FITID>X2</FITID><MEMO>SALARIO</MEMO></STMTTRN>
            </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
            """;

        var result = StatementParser.Parse("extrato.ofx", Encoding.UTF8.GetBytes(xml));

        Assert.False(result.IsCreditCard);
        Assert.Equal(2, result.Transactions.Count);
        Assert.Equal("UBER TRIP", result.Transactions[0].Description);
        Assert.Equal(-45m, result.Transactions[0].Amount);
        Assert.Equal("SALARIO", result.Transactions[1].Description);
    }

    [Fact]
    public void Latin1_file_is_decoded()
    {
        var text = NubankCardOfx.Replace("Pizzaria Sao Joao", "Pizzaria São João");
        var bytes = Encoding.Latin1.GetBytes(text);

        var result = StatementParser.Parse("fatura.ofx", bytes);

        Assert.Equal("Ifd*Pizzaria São João", result.Transactions[0].Description);
    }

    [Fact]
    public void Nubank_card_csv_treats_positive_amounts_as_expenses()
    {
        const string csv = """
            date,title,amount
            2026-12-01,"Amazon, Marketplace",120.50
            2026-12-02,Ifd*Burger,35.00
            2026-12-10,Pagamento recebido,-2500.00
            """;

        var result = StatementParser.Parse("Nubank_2026-12-20.csv", Encoding.UTF8.GetBytes(csv));

        Assert.Equal("Nubank", result.BankName);
        Assert.True(result.IsCreditCard);
        Assert.Equal(3, result.Transactions.Count);
        Assert.Equal("Amazon, Marketplace", result.Transactions[0].Description);
        Assert.Equal(-120.50m, result.Transactions[0].Amount);
        Assert.Equal(2500m, result.Transactions[2].Amount);
    }

    [Fact]
    public void Nubank_account_csv_keeps_signs_and_uses_identifier()
    {
        const string csv = """
            Data,Valor,Identificador,Descrição
            01/12/2026,-150.00,6751aa,Transferência enviada pelo Pix - Fulano
            05/12/2026,8000.00,6751bb,Transferência recebida - Salario
            """;

        var result = StatementParser.Parse("NU_conta.csv", Encoding.UTF8.GetBytes(csv));

        Assert.False(result.IsCreditCard);
        Assert.Equal(new DateOnly(2026, 12, 1), result.Transactions[0].Date);
        Assert.Equal(-150m, result.Transactions[0].Amount);
        Assert.Equal("6751aa", result.Transactions[0].ExternalId);
        Assert.Equal(8000m, result.Transactions[1].Amount);
    }

    [Fact]
    public void Generic_semicolon_csv_with_brazilian_numbers_and_preamble()
    {
        const string csv = """
            Extrato conta corrente
            Agência 0001;Conta 12345-6
            Data;Histórico;Valor
            02/12/2026;SUPERMERCADO DIA;-1.234,50
            03/12/2026;PIX RECEBIDO;300,00
            """;

        var result = StatementParser.Parse("extrato.csv", Encoding.UTF8.GetBytes(csv));

        Assert.Equal(2, result.Transactions.Count);
        Assert.Equal(-1234.50m, result.Transactions[0].Amount);
        Assert.Equal(300m, result.Transactions[1].Amount);
    }

    [Fact]
    public void Identical_rows_without_ids_get_distinct_stable_ids()
    {
        const string csv = """
            date,title,amount
            2026-12-01,Cafe,8.00
            2026-12-01,Cafe,8.00
            """;
        var bytes = Encoding.UTF8.GetBytes(csv);

        var first = StatementParser.Parse("a.csv", bytes);
        var second = StatementParser.Parse("a.csv", bytes);

        Assert.NotEqual(first.Transactions[0].ExternalId, first.Transactions[1].ExternalId);
        Assert.Equal(first.Transactions.Select(t => t.ExternalId), second.Transactions.Select(t => t.ExternalId));
    }

    [Fact]
    public void Pdf_is_rejected_with_friendly_message()
    {
        var ex = Assert.Throws<StatementFormatException>(() => StatementParser.Parse("fatura.pdf", "%PDF-1.4"u8.ToArray()));
        Assert.Contains("OFX", ex.Message);
    }

    [Theory]
    [InlineData("12.34", 12.34)]
    [InlineData("-12,34", -12.34)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("R$ 1.500", 1500)]
    [InlineData("50,00-", -50)]
    [InlineData("(10.00)", -10)]
    public void Amounts_in_both_formats(string raw, double expected)
    {
        Assert.True(AmountParser.TryParse(raw, out var value));
        Assert.Equal((decimal)expected, value);
    }
}
