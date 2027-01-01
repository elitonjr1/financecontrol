using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FinanceControl.Data;
using FinanceControl.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using FinanceControl.Domain.Categorization;
using FinanceControl.Services;

namespace FinanceControl.Controllers
{
    public sealed record SetCategoryInput(Guid CategoryId, bool CreateRule = true, string? Pattern = null);

    [ApiController]
    [Route("api/[controller]")]
    public class TransactionsController : ControllerBase
    {
        private readonly FinancasDbContext _context;
        private readonly CategoryService _categories;

        public TransactionsController(FinancasDbContext context, CategoryService categories)
        {
            _context = context;
            _categories = categories;
        }

        private Guid GetUserId()
        {
            return Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        }

        [Authorize]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Transaction>>> GetTransactions()
        {
            Guid userId = GetUserId();
            return await _context.Transactions
                .Where(t => t.UserId == userId)
                .ToListAsync();
        }

        [Authorize]
        [HttpGet("{id}")]
        public async Task<ActionResult<Transaction>> GetTransaction(Guid id)
        {
            Guid userId = GetUserId();
            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

            if (transaction == null)
                return NotFound();

            return transaction;
        }

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<Transaction>> PostTransaction(Transaction transaction)
        {
            transaction.UserId = GetUserId();

            _context.Transactions.Add(transaction);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetTransaction), new { id = transaction.Id }, transaction);
        }

        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutTransaction(Guid id, Transaction transaction)
        {
            Guid userId = GetUserId();

            if (id != transaction.Id)
                return BadRequest();

            var existing = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

            if (existing == null)
                return NotFound();

            // Copia campo a campo para não perder ExternalId (evita duplicar na próxima importação).
            existing.AccountId = transaction.AccountId;
            existing.Type = transaction.Type;
            existing.Amount = transaction.Amount;
            existing.Description = transaction.Description;
            existing.Date = transaction.Date;

            // O nome digitado manda; se não mudou, vale um CategoryId novo vindo no corpo.
            var nameChanged = existing.Category != transaction.Category;
            if (nameChanged || (transaction.CategoryId != null && transaction.CategoryId != existing.CategoryId))
            {
                var category = nameChanged
                    ? await _context.Categories.FirstOrDefaultAsync(c => c.UserId == userId && c.Name == transaction.Category)
                    : await _context.Categories.FirstOrDefaultAsync(c => c.UserId == userId && c.Id == transaction.CategoryId);
                existing.CategoryId = category?.Id;
                existing.Category = category?.Name ?? transaction.Category;
            }

            await _context.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// Corrige a categoria de um lançamento. Com createRule (padrão), cria uma regra a partir
        /// da descrição e já aplica aos lançamentos parecidos que estão em Outros, então a
        /// correção vale para os próximos extratos também.
        /// </summary>
        [Authorize]
        [HttpPatch("{id}/category")]
        public async Task<IActionResult> SetCategory(Guid id, SetCategoryInput input)
        {
            Guid userId = GetUserId();

            var transaction = await _context.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
            if (transaction == null)
                return NotFound();

            var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == input.CategoryId && c.UserId == userId);
            if (category == null)
                return BadRequest("Categoria não encontrada.");

            transaction.CategoryId = category.Id;
            transaction.Category = category.Name;

            string? pattern = null;
            if (input.CreateRule)
            {
                pattern = string.IsNullOrWhiteSpace(input.Pattern) ? Categorizer.SuggestPattern(transaction.Description) : input.Pattern.Trim();
                if (pattern.Length > 0 && !await _context.CategoryRules.AnyAsync(r => r.UserId == userId && r.Pattern == pattern && r.CategoryId == category.Id))
                {
                    _context.CategoryRules.Add(new CategoryRule
                    {
                        UserId = userId,
                        CategoryId = category.Id,
                        Pattern = pattern,
                        Priority = DefaultCategories.UserRulePriority,
                    });
                }
            }

            await _context.SaveChangesAsync();

            var similarUpdated = input.CreateRule ? await _categories.RecategorizeAsync(userId, onlyFallback: true) : 0;
            return Ok(new { transaction.Id, transaction.Category, rule = pattern, similarUpdated });
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTransaction(Guid id)
        {
            Guid userId = GetUserId();

            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

            if (transaction == null)
                return NotFound();

            _context.Transactions.Remove(transaction);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        [Authorize]
        [HttpGet("summary")]
        public async Task<ActionResult<object>> GetSummary()
        {
            Guid userId = GetUserId();

            var totalIncome = await _context.Transactions
                .Where(t => t.Type == "Income" && t.UserId == userId)
                .SumAsync(t => t.Amount);

            var totalExpense = await _context.Transactions
                .Where(t => t.Type == "Expense" && t.UserId == userId)
                .SumAsync(t => t.Amount);

            var balance = totalIncome - totalExpense;

            return Ok(new
            {
                totalIncome,
                totalExpense,
                balance
            });
        }
        
        [Authorize]
        [HttpGet("by-category")]
        public async Task<ActionResult<IEnumerable<object>>> GetTotalsByCategory()
        {
            Guid userId = GetUserId();

            var result = await _context.Transactions
                .Where(t => t.UserId == userId)
                .GroupBy(t => new { t.Category, t.Type })
                .Select(g => new
                {
                    category = g.Key.Category,
                    type = g.Key.Type,
                    total = g.Sum(t => t.Amount)
                })
                .ToListAsync();

            return Ok(result);
        }

        [Authorize]
        [HttpGet("by-month")]
        public async Task<ActionResult<IEnumerable<object>>> GetMonthlySummary()
        {
            Guid userId = GetUserId();

            var data = await _context.Transactions
                .Where(t => t.UserId == userId)
                .GroupBy(t => new { t.Type, Month = t.Date.Month, Year = t.Date.Year })
                .Select(g => new
                {
                    type = g.Key.Type,
                    month = g.Key.Month,
                    year = g.Key.Year,
                    total = g.Sum(t => t.Amount)
                })
                .OrderBy(g => g.year).ThenBy(g => g.month)
                .ToListAsync();

            return Ok(data);
        }
        
        
    }
}
