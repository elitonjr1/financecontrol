namespace FinanceControl.Domain.Categorization;

/// <param name="Priority">
/// Desempate entre categorias: nomes de plataforma (iFood, Rappi) valem mais que
/// palavras genéricas (restaurante, pizzaria), porque "IFD*PIZZARIA" é delivery.
/// Regras criadas pelo usuário usam prioridade 100 e sempre ganham.
/// </param>
public sealed record DefaultCategory(string Name, string Kind, int Essentiality, string[] Patterns, int Priority = 0);

/// <summary>
/// Categorias e regras criadas na primeira vez que o usuário importa ou abre
/// as categorias. Tudo editável depois pela API.
/// </summary>
public static class DefaultCategories
{
    public const string FallbackExpense = "Outros";
    public const string FallbackIncome = "Outras receitas";

    /// <summary>Prioridade das regras que o usuário cria ou que nascem de uma correção.</summary>
    public const int UserRulePriority = 100;

    public static readonly IReadOnlyList<DefaultCategory> All =
    [
        new("Moradia", CategoryKind.Expense, Essentiality.Essential,
            ["ALUGUEL", "CONDOMINIO", "IPTU", "QUINTOANDAR"]),
        new("Contas da casa", CategoryKind.Expense, Essentiality.Essential,
            ["ENEL", "LIGHT SA", "CEMIG", "SABESP", "CEDAE", "COPEL", "CPFL", "COMGAS", "NATURGY", "VIVO", "CLARO", "TIM", "NET SERVICOS"]),
        new("Mercado", CategoryKind.Expense, Essentiality.High,
            ["SUPERMERCADO", "MERCADO", "ASSAI", "ATACADAO", "CARREFOUR", "PAO DE ACUCAR", "HORTIFRUTI", "SAMS CLUB", "MINUTO PA", "OXXO"]),
        new("Saúde", CategoryKind.Expense, Essentiality.Essential,
            ["FARMACIA", "DROGARIA", "DROGASIL", "DROGA RAIA", "RAIA", "PAGUE MENOS", "PANVEL", "HOSPITAL", "CLINICA", "LABORATORIO", "UNIMED", "AMIL", "HAPVIDA", "BRADESCO SAUDE"]),
        new("Transporte", CategoryKind.Expense, Essentiality.High,
            ["UBER", "99APP", "99 TECNOLOGIA", "99 POP", "POSTO", "SHELL", "IPIRANGA", "PETROBRAS", "BR MANIA", "ESTACIONAMENTO", "ESTAPAR", "SEM PARAR", "VELOE", "CONECTCAR", "METRO", "BILHETE UNICO"]),
        new("Delivery", CategoryKind.Expense, Essentiality.Low,
            ["IFOOD", "IFD", "UBER EATS", "RAPPI", "ZE DELIVERY", "AIQFOME", "JAMES DELIVERY"], Priority: 10),
        new("Restaurantes", CategoryKind.Expense, Essentiality.Low,
            ["RESTAURANTE", "LANCHONETE", "PADARIA", "BAR", "PIZZARIA", "HAMBURGUERIA", "MCDONALDS", "BURGER KING", "OUTBACK", "STARBUCKS", "CAFE", "SUBWAY", "HABIBS"]),
        new("Jogos", CategoryKind.Expense, Essentiality.Superfluous,
            ["STEAM", "STEAMGAMES", "VALVE", "PLAYSTATION", "PSN", "SONY INTERACTIVE", "XBOX", "NINTENDO", "NUUVEM", "EPIC GAMES", "RIOT", "BLIZZARD", "GOOGLE PLAY", "FACEIT", "REFRAG", "GAMERSCLUB", "GAMERS CLUB", "CODASHOP", "RAZER GOLD"]),
        new("Assinaturas e apps", CategoryKind.Expense, Essentiality.Low,
            ["NETFLIX", "SPOTIFY", "AMAZON PRIME", "PRIME VIDEO", "DISNEY", "HBO", "MAX COM", "YOUTUBE", "DEEZER", "GLOBOPLAY", "APPLE COM BILL", "APPLE COM", "ICLOUD", "CLAUDE AI", "ANTHROPIC", "OPENAI", "CHATGPT", "HETZNER", "GITHUB", "RENDER COM", "VERCEL"]),
        new("Compras", CategoryKind.Expense, Essentiality.Low,
            ["MERCADO LIVRE", "MERCADOLIVRE", "AMAZON", "AMAZON MARKETPLACE", "SHOPEE", "SHEIN", "ALIEXPRESS", "MAGALU", "MAGAZINE LUIZA", "AMERICANAS", "CASAS BAHIA", "RENNER", "RIACHUELO", "ZARA", "KABUM"]),
        new("Lazer", CategoryKind.Expense, Essentiality.Superfluous,
            ["CINEMA", "CINEMARK", "INGRESSO", "INGRESSO COM", "SYMPLA", "EVENTIM", "TICKETMASTER", "SHOW"]),
        new("Esporte", CategoryKind.Expense, Essentiality.Medium,
            ["CENTAURO", "DECATHLON", "NETSHOES", "SMART FIT", "SMARTFIT", "ACADEMIA", "STRAVA", "TICKET SPORTS", "TICKETSPORTS"]),
        new("Educação", CategoryKind.Expense, Essentiality.High,
            ["CURSO", "UDEMY", "ALURA", "FACULDADE", "ESCOLA", "COURSERA", "LIVRARIA"]),
        new("Impostos e tarifas", CategoryKind.Expense, Essentiality.Essential,
            ["IOF", "TARIFA", "ANUIDADE", "JUROS", "MULTA", "DARF", "IPVA", "DETRAN", "ENCARGOS"]),
        new(FallbackExpense, CategoryKind.Expense, Essentiality.Medium, ["MERCADO PAGO", "MERCADOPAGO"]),

        new("Salário", CategoryKind.Income, Essentiality.Essential,
            ["SALARIO", "FOLHA", "PAGTO SALARIO", "PROVENTOS", "REMUNERACAO"]),
        new(FallbackIncome, CategoryKind.Income, Essentiality.Essential,
            ["RENDIMENTO", "RENDIMENTOS", "CASHBACK"]),

        new("Transferências e fatura", CategoryKind.Ignore, Essentiality.Essential,
            ["PAGAMENTO DE FATURA", "PAGAMENTO FATURA", "PAGAMENTO RECEBIDO", "PAGTO FATURA", "TRANSFERENCIA ENTRE CONTAS"], Priority: 10),
        new("Investimentos", CategoryKind.Ignore, Essentiality.Essential,
            ["APLICACAO", "RESGATE", "RDB", "CDB", "TESOURO DIRETO", "CAIXINHA", "GUARDADO"], Priority: 5),
    ];

    public static IEnumerable<CategoryRuleDefinition> Rules =>
        All.SelectMany(c => c.Patterns.Select(p => new CategoryRuleDefinition(p, c.Name, c.Priority)));
}
