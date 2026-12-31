using System.Net.Http.Json;
using System.Text.Json;

namespace FinanceControl.Services
{
    /// <summary>
    /// Chamadas mínimas à API de bots do Telegram (sendMessage, getFile), sem pacote extra.
    /// Sem Telegram:BotToken configurado, tudo vira no-op e só registra no log.
    /// </summary>
    public class TelegramClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<TelegramClient> _logger;
        private readonly string? _token;

        public TelegramClient(HttpClient http, IConfiguration config, ILogger<TelegramClient> logger)
        {
            _http = http;
            _logger = logger;
            _token = config["Telegram:BotToken"];
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_token);

        public async Task SendMessageAsync(long chatId, string text, CancellationToken ct = default)
        {
            if (!IsConfigured)
            {
                _logger.LogInformation("Telegram não configurado; mensagem para {ChatId} não enviada.", chatId);
                return;
            }

            try
            {
                using var response = await _http.PostAsJsonAsync(
                    $"https://api.telegram.org/bot{_token}/sendMessage",
                    new { chat_id = chatId, text, disable_web_page_preview = true },
                    ct);
                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Telegram sendMessage respondeu {Status}.", (int)response.StatusCode);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning(ex, "Falha ao enviar mensagem no Telegram.");
            }
        }

        /// <summary>Baixa um arquivo mandado ao bot (limite do Telegram: 20 MB).</summary>
        public async Task<byte[]?> DownloadFileAsync(string fileId, CancellationToken ct = default)
        {
            if (!IsConfigured)
                return null;

            using var info = await _http.GetAsync($"https://api.telegram.org/bot{_token}/getFile?file_id={Uri.EscapeDataString(fileId)}", ct);
            if (!info.IsSuccessStatusCode)
                return null;

            using var json = JsonDocument.Parse(await info.Content.ReadAsStringAsync(ct));
            if (!json.RootElement.TryGetProperty("result", out var result) ||
                !result.TryGetProperty("file_path", out var pathElement) ||
                pathElement.GetString() is not { Length: > 0 } path)
                return null;

            return await _http.GetByteArrayAsync($"https://api.telegram.org/file/bot{_token}/{path}", ct);
        }
    }
}
