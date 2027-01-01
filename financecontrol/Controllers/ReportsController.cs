using FinanceControl.Domain.Reports;
using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceControl.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class ReportsController : ControllerBase
    {
        private readonly ReportService _reports;
        private readonly BudgetService _budgets;

        public ReportsController(ReportService reports, BudgetService budgets)
        {
            _reports = reports;
            _budgets = budgets;
        }

        /// <summary>Resumo do mês: quanto entrou, saiu, sobrou, gasto por categoria e os limites.</summary>
        [HttpGet("monthly")]
        public async Task<IActionResult> Monthly([FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = (year ?? AppClock.CurrentMonth().Year, month ?? AppClock.CurrentMonth().Month);
            if (!AppClock.IsValidMonth(y, m))
                return BadRequest("Mês inválido.");

            MonthlySummary summary = await _reports.GetMonthlyAsync(User.GetUserId(), y, m);
            var budget = await _budgets.GetStatusAsync(User.GetUserId(), y, m);
            return Ok(new { year = y, month = m, summary, budget });
        }

        /// <summary>Entradas, saídas e sobra dos últimos meses.</summary>
        [HttpGet("history")]
        public async Task<IActionResult> History([FromQuery] int months = 6) =>
            Ok(await _reports.GetHistoryAsync(User.GetUserId(), months));
    }
}
