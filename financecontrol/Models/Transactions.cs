using System;

namespace FinanceControl.Models
{
    public class Transaction
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid AccountId { get; set; }
        public Account? Account { get; set; }
        public string Type { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public Guid UserId { get; set; }
        public User? User { get; set; }
        /// <summary>Categoria ligada ao lançamento. O campo Category guarda o nome, para o front atual continuar funcionando.</summary>
        public Guid? CategoryId { get; set; }
        /// <summary>Identificador do lançamento no banco (FITID do OFX ou hash), usado para não importar duplicado.</summary>
        public string? ExternalId { get; set; }
    }
}