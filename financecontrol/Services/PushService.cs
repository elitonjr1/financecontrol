using System.Net;
using System.Text;
using System.Text.Json;
using FinanceControl.Data;
using FinanceControl.Domain.Push;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    /// <summary>
    /// Envia notificações Web Push. Precisa de Push:VapidPublicKey e Push:VapidPrivateKey
    /// (gere com: dotnet financecontrol.dll generate-vapid-keys). Sem elas, não envia nada.
    /// </summary>
    public class PushService
    {
        private readonly HttpClient _http;
        private readonly FinancasDbContext _db;
        private readonly ILogger<PushService> _logger;
        private readonly WebPushCrypto.VapidKeys? _keys;
        private readonly string _subject;

        public PushService(HttpClient http, FinancasDbContext db, IConfiguration config, ILogger<PushService> logger)
        {
            _http = http;
            _db = db;
            _logger = logger;
            var publicKey = config["Push:VapidPublicKey"];
            var privateKey = config["Push:VapidPrivateKey"];
            _keys = string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey)
                ? null
                : new WebPushCrypto.VapidKeys(publicKey.Trim(), privateKey.Trim());
            // O serviço da Apple exige um "sub" válido: mailto: ou https://
            _subject = config["Push:Subject"] is { Length: > 0 } s ? s : "https://myfinancecontrol.vercel.app";
        }

        public bool IsConfigured => _keys is not null;
        public string? PublicKey => _keys?.PublicKey;

        public async Task SubscribeAsync(Guid userId, string endpoint, string p256dh, string auth)
        {
            var existing = await _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint);
            if (existing is null)
            {
                _db.PushSubscriptions.Add(new PushSubscription { UserId = userId, Endpoint = endpoint, P256dh = p256dh, Auth = auth });
            }
            else
            {
                existing.UserId = userId;
                existing.P256dh = p256dh;
                existing.Auth = auth;
            }
            await _db.SaveChangesAsync();
        }

        public Task<int> UnsubscribeAsync(Guid userId, string endpoint) =>
            _db.PushSubscriptions.Where(s => s.UserId == userId && s.Endpoint == endpoint).ExecuteDeleteAsync();

        /// <returns>Quantos aparelhos receberam.</returns>
        public async Task<int> SendAsync(Guid userId, string title, string body, string url = "/")
        {
            if (_keys is null)
            {
                _logger.LogInformation("Push não configurado; notificação não enviada.");
                return 0;
            }

            var subscriptions = await _db.PushSubscriptions.Where(s => s.UserId == userId).ToListAsync();
            var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { title, body, url }));
            var delivered = 0;

            foreach (var sub in subscriptions)
            {
                try
                {
                    var content = WebPushCrypto.Encrypt(payload, Base64Url.Decode(sub.P256dh), Base64Url.Decode(sub.Auth));
                    using var request = new HttpRequestMessage(HttpMethod.Post, sub.Endpoint) { Content = new ByteArrayContent(content) };
                    request.Content.Headers.ContentType = new("application/octet-stream");
                    request.Content.Headers.ContentEncoding.Add("aes128gcm");
                    request.Headers.TryAddWithoutValidation("TTL", "86400");
                    request.Headers.TryAddWithoutValidation("Urgency", "normal");
                    request.Headers.TryAddWithoutValidation("Authorization", WebPushCrypto.VapidAuthorization(sub.Endpoint, _subject, _keys, DateTimeOffset.UtcNow));

                    using var response = await _http.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        delivered++;
                    }
                    else if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                    {
                        // O aparelho cancelou a assinatura (app removido, permissão retirada).
                        _db.PushSubscriptions.Remove(sub);
                    }
                    else
                    {
                        _logger.LogWarning("Push recusado com {Status}: {Body}", (int)response.StatusCode, await response.Content.ReadAsStringAsync());
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException or ArgumentException or System.Security.Cryptography.CryptographicException)
                {
                    _logger.LogWarning(ex, "Falha ao enviar push.");
                }
            }

            await _db.SaveChangesAsync();
            return delivered;
        }
    }
}
