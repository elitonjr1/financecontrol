using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FinanceControl.Data;
using FinanceControl.Domain;
using FinanceControl.Domain.Import;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    /// <summary>
    /// Trata as mensagens que chegam ao bot pelo webhook.
    ///
    /// Comandos: /vincular CODIGO, /resumo, /metas, /meta VALOR, /renda VALOR, /ajuda.
    /// Arquivo OFX ou CSV mandado ao bot (compartilhar do app do banco) é importado na hora.
    /// </summary>
    public class TelegramBotService
    {
        private const string Help =
            "Comandos:\n" +
            "/resumo – entradas, saídas e o que sobrou no mês\n" +
            "/metas – como estão os limites do mês\n" +
            "/meta 1000 – quanto você quer guardar por mês\n" +
            "/renda 8000 – sua renda mensal (opcional, se o extrato não mostra o salário)\n\n" +
            "Para importar, mande aqui o arquivo OFX ou CSV do extrato ou da fatura.";

        private readonly FinancasDbContext _db;
        private readonly TelegramClient _telegram;
        private readonly ImportService _import;
        private readonly ReportService _reports;
        private readonly BudgetService _budgets;
        private readonly ILogger<TelegramBotService> _logger;

        public TelegramBotService(FinancasDbContext db, TelegramClient telegram, ImportService import, ReportService reports, BudgetService budgets, ILogger<TelegramBotService> logger)
        {
            _db = db;
            _telegram = telegram;
            _import = import;
            _reports = reports;
            _budgets = budgets;
            _logger = logger;
        }

        public async Task<string> CreateLinkCodeAsync(Guid userId)
        {
            var user = await _db.Users.FirstAsync(u => u.Id == userId);
            user.TelegramLinkCode = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString(CultureInfo.InvariantCulture);
            user.TelegramLinkCodeExpiresAt = DateTime.UtcNow.AddMinutes(15);
            await _db.SaveChangesAsync();
            return user.TelegramLinkCode;
        }

        public async Task HandleUpdateAsync(JsonElement update, CancellationToken ct)
        {
            if (!update.TryGetProperty("message", out var message) ||
                !message.TryGetProperty("chat", out var chat) ||
                !chat.TryGetProperty("id", out var chatIdElement) ||
                !chatIdElement.TryGetInt64(out var chatId))
                return;

            var text = message.TryGetProperty("text", out var t) ? t.GetString()?.Trim() ?? string.Empty : string.Empty;
            var (command, argument) = SplitCommand(text);

            if (command is "/vincular" or "/start" && argument.Length > 0)
            {
                await LinkAsync(chatId, argument, ct);
                return;
            }

            var user = await _db.Users.FirstOrDefaultAsync(u => u.TelegramChatId == chatId, ct);
            if (user is null)
            {
                await _telegram.SendMessageAsync(chatId,
                    "Este chat ainda não está ligado a uma conta do financecontrol. Gere um código no app (POST /api/telegram/link) e mande /vincular CODIGO aqui.", ct);
                return;
            }

            try
            {
                if (message.TryGetProperty("document", out var document))
                {
                    await ImportDocumentAsync(user.Id, chatId, document, ct);
                    return;
                }

                var reply = command switch
                {
                    "/resumo" => await SummaryTextAsync(user.Id),
                    "/metas" => await BudgetTextAsync(user.Id),
                    "/meta" => await SetGoalAsync(user.Id, argument),
                    "/renda" => await SetIncomeAsync(user.Id, argument),
                    _ => Help,
                };
                await _telegram.SendMessageAsync(chatId, reply, ct);
            }
            catch (StatementFormatException ex)
            {
                await _telegram.SendMessageAsync(chatId, ex.Message, ct);
            }
            catch (InvalidOperationException ex)
            {
                await _telegram.SendMessageAsync(chatId, ex.Message, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao tratar mensagem do Telegram.");
                await _telegram.SendMessageAsync(chatId, "Algo deu errado aqui. Tente de novo em instantes.", ct);
            }
        }

        private async Task LinkAsync(long chatId, string code, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var user = await _db.Users.FirstOrDefaultAsync(u => u.TelegramLinkCode == code && u.TelegramLinkCodeExpiresAt > now, ct);
            if (user is null)
            {
                await _telegram.SendMessageAsync(chatId, "Código inválido ou vencido. Gere outro no app.", ct);
                return;
            }

            user.TelegramChatId = chatId;
            user.TelegramLinkCode = null;
            user.TelegramLinkCodeExpiresAt = null;
            await _db.SaveChangesAsync(ct);
            await _telegram.SendMessageAsync(chatId, "Pronto, este chat agora recebe seus avisos de limite.\n\n" + Help, ct);
        }

        private async Task ImportDocumentAsync(Guid userId, long chatId, JsonElement document, CancellationToken ct)
        {
            var fileId = document.TryGetProperty("file_id", out var f) ? f.GetString() : null;
            var fileName = document.TryGetProperty("file_name", out var n) ? n.GetString() ?? "extrato" : "extrato";
            if (fileId is null)
                return;

            var bytes = await _telegram.DownloadFileAsync(fileId, ct);
            if (bytes is null)
            {
                await _telegram.SendMessageAsync(chatId, "Não consegui baixar o arquivo. O limite do Telegram para bots é 20 MB.", ct);
                return;
            }

            var result = await _import.ImportAsync(userId, fileName, bytes, sendTelegramAlerts: false);

            var sb = new StringBuilder();
            sb.Append($"Importei {result.Imported} lançamentos de {result.Account}");
            if (result.Duplicates > 0)
                sb.Append($" ({result.Duplicates} já estavam aqui)");
            sb.Append('.');
            if (result.Uncategorized > 0)
                sb.Append($" {result.Uncategorized} ficaram em Outros; corrija um e eu aprendo a regra.");
            foreach (var alert in result.Alerts)
                sb.Append("\n\n").Append(alert.Text);

            await _telegram.SendMessageAsync(chatId, sb.ToString(), ct);
        }

        private async Task<string> SummaryTextAsync(Guid userId)
        {
            var (year, month) = AppClock.CurrentMonth();
            var s = await _reports.GetMonthlyAsync(userId, year, month);

            var sb = new StringBuilder();
            sb.AppendLine($"Resumo de {Money.MonthName(month)}:");
            sb.AppendLine($"Entrou {Money.Format(s.Income)}, saiu {Money.Format(s.Expenses)}, sobrou {Money.Format(s.Savings)}.");
            var top = s.Categories.Where(c => c.Kind == "Expense" && c.Total > 0).Take(5).ToList();
            if (top.Count > 0)
            {
                sb.AppendLine();
                foreach (var c in top)
                    sb.AppendLine($"{c.Category}: {Money.Format(c.Total)} ({c.PercentOfExpenses.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',')}%)");
            }
            return sb.ToString().TrimEnd();
        }

        private async Task<string> BudgetTextAsync(Guid userId)
        {
            var (year, month) = AppClock.CurrentMonth();
            await _budgets.EnsureBudgetsAsync(userId, year, month);
            var status = await _budgets.GetStatusAsync(userId, year, month);
            if (status.Lines.Count == 0)
                return "Ainda não há limites para este mês. Defina a meta com /meta 1000 e mande um extrato.";

            var sb = new StringBuilder();
            sb.AppendLine($"Limites de {Money.MonthName(month)}:");
            foreach (var l in status.Lines)
            {
                var mark = l.Status switch { "estourou" => "🚫", "perto" => "⚠️", _ => "✅" };
                sb.AppendLine($"{mark} {l.Category}: {Money.Format(l.Spent)} de {Money.Format(l.Limit)} ({l.Percent}%)");
            }
            return sb.ToString().TrimEnd();
        }

        private async Task<string> SetGoalAsync(Guid userId, string argument)
        {
            if (!AmountParser.TryParse(argument, out var amount) || amount < 0)
                return "Mande o valor junto, por exemplo: /meta 1000";

            await _budgets.SetGoalAsync(userId, amount, null, null, keepIncome: true);
            var (year, month) = AppClock.CurrentMonth();
            var result = await _budgets.GenerateAsync(userId, year, month);
            return result.Message + "\n\n" + await BudgetTextAsync(userId);
        }

        private async Task<string> SetIncomeAsync(Guid userId, string argument)
        {
            if (!AmountParser.TryParse(argument, out var income) || income <= 0)
                return "Mande o valor junto, por exemplo: /renda 8000";

            var goal = await _budgets.GetGoalAsync(userId);
            await _budgets.SetGoalAsync(userId, goal?.MonthlyAmount ?? 0, income, null);
            return goal is null
                ? $"Anotei sua renda de {Money.Format(income)}. Agora defina quanto quer guardar com /meta VALOR."
                : $"Anotei sua renda de {Money.Format(income)}. Mande /meta {goal.MonthlyAmount.ToString("0", CultureInfo.InvariantCulture)} para recalcular os limites.";
        }

        private static (string Command, string Argument) SplitCommand(string text)
        {
            if (!text.StartsWith('/'))
                return (string.Empty, string.Empty);

            var space = text.IndexOf(' ');
            var command = (space < 0 ? text : text[..space]).ToLowerInvariant();
            var at = command.IndexOf('@'); // /metas@MeuBot em grupos
            if (at >= 0)
                command = command[..at];
            var argument = space < 0 ? string.Empty : text[(space + 1)..].Trim();
            return (command, argument);
        }
    }
}
