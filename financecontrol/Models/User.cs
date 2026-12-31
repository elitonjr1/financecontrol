using System;

namespace FinanceControl.Models
{
    public class User
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        /// <summary>Chat do Telegram que recebe avisos e manda extratos.</summary>
        public long? TelegramChatId { get; set; }
        public string? TelegramLinkCode { get; set; }
        public DateTime? TelegramLinkCodeExpiresAt { get; set; }
    }
}
