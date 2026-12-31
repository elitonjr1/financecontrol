using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceControl.Controllers
{
    public sealed record GoalInput(decimal MonthlyAmount, decimal? MonthlyIncome, int? HistoryMonths);
    public sealed record LimitInput(decimal Limit);

    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class BudgetsController : ControllerBase
    {
        private readonly BudgetService _budgets;
        private readonly BudgetAlertService _alerts;

        public BudgetsController(BudgetService budgets, BudgetAlertService alerts)
        {
            _budgets = budgets;
            _alerts = alerts;
        }

        [HttpGet("goal")]
        public async Task<IActionResult> GetGoal() =>
            await _budgets.GetGoalAsync(User.GetUserId()) is { } goal ? Ok(goal) : NotFound();

        /// <summary>Define quanto guardar por mês. MonthlyIncome é opcional; sem ele, usa a média das receitas importadas.</summary>
        [HttpPut("goal")]
        public async Task<IActionResult> SetGoal(GoalInput input)
        {
            if (input.MonthlyAmount < 0 || input.MonthlyIncome < 0)
                return BadRequest("Valores não podem ser negativos.");
            return Ok(await _budgets.SetGoalAsync(User.GetUserId(), input.MonthlyAmount, input.MonthlyIncome, input.HistoryMonths));
        }

        /// <summary>Calcula os limites do mês (padrão: mês atual) a partir do gasto médio e da meta.</summary>
        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = Resolve(year, month);
            if (!AppClock.IsValidMonth(y, m))
                return BadRequest("Mês inválido.");

            try
            {
                var userId = User.GetUserId();
                var result = await _budgets.GenerateAsync(userId, y, m);
                var alerts = (y, m) == AppClock.CurrentMonth()
                    ? await _alerts.CheckAsync(userId, y, m)
                    : new List<AlertMessage>();
                return Ok(new { result.Message, result.MonthsUsed, result.Plan, alerts });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        /// <summary>Limites do mês com quanto já foi gasto em cada categoria.</summary>
        [HttpGet]
        public async Task<IActionResult> Status([FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = Resolve(year, month);
            if (!AppClock.IsValidMonth(y, m))
                return BadRequest("Mês inválido.");
            return Ok(await _budgets.GetStatusAsync(User.GetUserId(), y, m));
        }

        /// <summary>Avisos de limite do mês (80% e 100%), mais recentes primeiro.</summary>
        [HttpGet("alerts")]
        public async Task<IActionResult> Alerts([FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = Resolve(year, month);
            if (!AppClock.IsValidMonth(y, m))
                return BadRequest("Mês inválido.");
            return Ok(await _alerts.ListAsync(User.GetUserId(), y, m));
        }

        /// <summary>Fixa o limite de uma categoria no mês. A geração automática respeita esse valor.</summary>
        [HttpPut("{categoryId}")]
        public async Task<IActionResult> SetLimit(Guid categoryId, LimitInput input, [FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = Resolve(year, month);
            if (!AppClock.IsValidMonth(y, m))
                return BadRequest("Mês inválido.");
            return Ok(await _budgets.SetManualLimitAsync(User.GetUserId(), categoryId, y, m, input.Limit));
        }

        /// <summary>Tira o limite manual; a categoria volta a ser calculada na próxima geração.</summary>
        [HttpDelete("{categoryId}")]
        public async Task<IActionResult> ClearLimit(Guid categoryId, [FromQuery] int? year, [FromQuery] int? month)
        {
            var (y, m) = Resolve(year, month);
            return await _budgets.ClearManualLimitAsync(User.GetUserId(), categoryId, y, m) ? NoContent() : NotFound();
        }

        private static (int Year, int Month) Resolve(int? year, int? month)
        {
            var (cy, cm) = AppClock.CurrentMonth();
            return (year ?? cy, month ?? cm);
        }
    }
}
