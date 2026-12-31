using FinanceControl.Domain.Import;
using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceControl.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class ImportController : ControllerBase
    {
        private readonly ImportService _import;

        public ImportController(ImportService import) => _import = import;

        /// <summary>
        /// Importa um extrato ou fatura em OFX ou CSV. Pode mandar o mesmo arquivo de novo:
        /// lançamentos já importados são ignorados.
        /// </summary>
        /// <param name="file">Arquivo .ofx ou .csv.</param>
        /// <param name="account">Opcional: nome da conta, como "Nubank cartão".</param>
        /// <param name="positiveIsExpense">Opcional: true para CSV de cartão em que gasto vem positivo.</param>
        [HttpPost]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<ActionResult<ImportResult>> Import(IFormFile file, [FromQuery] string? account, [FromQuery] bool? positiveIsExpense)
        {
            if (file is null || file.Length == 0)
                return BadRequest("Mande o arquivo no campo 'file'.");

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);

            try
            {
                return Ok(await _import.ImportAsync(User.GetUserId(), file.FileName, ms.ToArray(), account, positiveIsExpense));
            }
            catch (StatementFormatException ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
