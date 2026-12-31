using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceControl.Data;
using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TelegramController : ControllerBase
    {
        private readonly TelegramBotService _bot;
        private readonly FinancasDbContext _db;
        private readonly IConfiguration _config;

        public TelegramController(TelegramBotService bot, FinancasDbContext db, IConfiguration config)
        {
            _bot = bot;
            _db = db;
            _config = config;
        }

        /// <summary>Gera um código de 6 dígitos (vale 15 min) para ligar seu chat do Telegram.</summary>
        [Authorize]
        [HttpPost("link")]
        public async Task<IActionResult> CreateLink()
        {
            var code = await _bot.CreateLinkCodeAsync(User.GetUserId());
            return Ok(new { code, instructions = $"Mande /vincular {code} para o bot no Telegram." });
        }

        [Authorize]
        [HttpDelete("link")]
        public async Task<IActionResult> Unlink()
        {
            var userId = User.GetUserId();
            await _db.Users.Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.TelegramChatId, (long?)null));
            return NoContent();
        }

        /// <summary>
        /// Recebe as mensagens do bot. O Telegram manda o segredo configurado no setWebhook
        /// no cabeçalho X-Telegram-Bot-Api-Secret-Token; sem ele, a chamada é recusada.
        /// </summary>
        [AllowAnonymous]
        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook([FromBody] JsonElement update, CancellationToken ct)
        {
            var secret = _config["Telegram:WebhookSecret"];
            if (string.IsNullOrWhiteSpace(secret))
                return NotFound();

            var received = Request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString();
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(secret)))
                return Unauthorized();

            await _bot.HandleUpdateAsync(update, ct);
            // Sempre 200: se responder erro, o Telegram reenvia a mesma mensagem várias vezes.
            return Ok();
        }
    }
}
