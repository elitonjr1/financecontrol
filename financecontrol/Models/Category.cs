namespace FinanceControl.Models
{
    /// <summary>Categoria de lançamento, por usuário.</summary>
    public class Category
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Expense, Income ou Ignore (ver Domain.Categorization.CategoryKind).</summary>
        public string Kind { get; set; } = "Expense";
        /// <summary>1 (supérfluo) a 5 (essencial). O planejador de metas corta primeiro os menores.</summary>
        public int Essentiality { get; set; } = 3;
    }

    /// <summary>Regra de categorização: se a descrição contém Pattern, vai para a categoria.</summary>
    public class CategoryRule
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public Guid CategoryId { get; set; }
        public string Pattern { get; set; } = string.Empty;
        public int Priority { get; set; }
    }

    /// <summary>Meta de economia mensal do usuário.</summary>
    public class SavingsGoal
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public decimal MonthlyAmount { get; set; }
        /// <summary>Renda mensal informada. Quando nula, usa a média de receitas importadas.</summary>
        public decimal? MonthlyIncome { get; set; }
        /// <summary>Quantos meses anteriores entram na média de gastos.</summary>
        public int HistoryMonths { get; set; } = 3;
    }

    /// <summary>Limite de gasto de uma categoria num mês.</summary>
    public class CategoryBudget
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public Guid CategoryId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        /// <summary>Gasto médio que serviu de base para o limite.</summary>
        public decimal Baseline { get; set; }
        public decimal Limit { get; set; }
        /// <summary>true quando o usuário definiu o limite à mão; a geração automática não mexe.</summary>
        public bool IsManual { get; set; }
    }

    /// <summary>Registro de aviso enviado, para não repetir o mesmo aviso.</summary>
    public class BudgetAlert
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid UserId { get; set; }
        public Guid CategoryId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        /// <summary>80 ou 100.</summary>
        public int Threshold { get; set; }
        public DateTime SentAt { get; set; } = DateTime.UtcNow;
    }
}
