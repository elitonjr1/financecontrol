using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceControl.Controllers
{
    public sealed record PushKeys(string P256dh, string Auth);
    public sealed record PushSubscriptionInput(string Endpoint, PushKeys Keys);
    public sealed record PushUnsubscribeInput(string Endpoint);

    [ApiController]
    [Route("api/[controller]")]
    public class PushController : ControllerBase
    {
        private readonly PushService _push;

        public PushController(PushService push) => _push = push;

        /// <summary>Chave pública VAPID que o app usa para assinar as notificações.</summary>
        [AllowAnonymous]
        [HttpGet("public-key")]
        public IActionResult PublicKey() =>
            _push.PublicKey is { } key ? Ok(new { publicKey = key }) : NotFound("Notificações ainda não configuradas no servidor.");

        [Authorize]
        [HttpPost("subscribe")]
        public async Task<IActionResult> Subscribe(PushSubscriptionInput input)
        {
            if (!Uri.TryCreate(input.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return BadRequest("Endpoint inválido.");
            if (string.IsNullOrWhiteSpace(input.Keys?.P256dh) || string.IsNullOrWhiteSpace(input.Keys?.Auth))
                return BadRequest("Chaves da assinatura ausentes.");

            await _push.SubscribeAsync(User.GetUserId(), input.Endpoint, input.Keys.P256dh, input.Keys.Auth);
            return NoContent();
        }

        [Authorize]
        [HttpPost("unsubscribe")]
        public async Task<IActionResult> Unsubscribe(PushUnsubscribeInput input)
        {
            await _push.UnsubscribeAsync(User.GetUserId(), input.Endpoint);
            return NoContent();
        }

        /// <summary>Manda uma notificação de teste para os aparelhos do usuário.</summary>
        [Authorize]
        [HttpPost("test")]
        public async Task<IActionResult> Test()
        {
            var delivered = await _push.SendAsync(User.GetUserId(), "FinanceControl", "As notificações estão funcionando.");
            return Ok(new { delivered });
        }
    }
}
