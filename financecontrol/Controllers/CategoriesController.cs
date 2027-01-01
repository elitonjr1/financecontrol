using FinanceControl.Data;
using FinanceControl.Domain.Categorization;
using FinanceControl.Models;
using FinanceControl.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Controllers
{
    public sealed record CategoryInput(string Name, string Kind, int Essentiality);
    public sealed record RuleInput(string Pattern, Guid CategoryId, int? Priority);

    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class CategoriesController : ControllerBase
    {
        private readonly FinancasDbContext _db;
        private readonly CategoryService _categories;

        public CategoriesController(FinancasDbContext db, CategoryService categories)
        {
            _db = db;
            _categories = categories;
        }

        /// <summary>Lista as categorias (cria as padrão na primeira chamada).</summary>
        [HttpGet]
        public async Task<IActionResult> List()
        {
            var userId = User.GetUserId();
            var categories = await _categories.EnsureDefaultsAsync(userId);
            var ruleCounts = await _db.CategoryRules.Where(r => r.UserId == userId)
                .GroupBy(r => r.CategoryId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return Ok(categories
                .OrderBy(c => c.Kind).ThenBy(c => c.Essentiality).ThenBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.Kind, c.Essentiality, rules = ruleCounts.GetValueOrDefault(c.Id) }));
        }

        [HttpPost]
        public async Task<IActionResult> Create(CategoryInput input)
        {
            var userId = User.GetUserId();
            if (Validate(input) is { } error)
                return BadRequest(error);
            if (await _db.Categories.AnyAsync(c => c.UserId == userId && c.Name == input.Name.Trim()))
                return Conflict("Já existe uma categoria com esse nome.");

            var category = new Category { UserId = userId, Name = input.Name.Trim(), Kind = input.Kind, Essentiality = input.Essentiality };
            _db.Categories.Add(category);
            await _db.SaveChangesAsync();
            return Ok(category);
        }

        /// <summary>Renomeia ou muda tipo/essencialidade. Os lançamentos acompanham o novo nome.</summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, CategoryInput input)
        {
            var userId = User.GetUserId();
            if (Validate(input) is { } error)
                return BadRequest(error);

            var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
            if (category is null)
                return NotFound();

            var newName = input.Name.Trim();
            if (CategoryService.IsFallback(category.Name) && newName != category.Name)
                return BadRequest("As categorias Outros e Outras receitas não podem ser renomeadas.");
            if (newName != category.Name && await _db.Categories.AnyAsync(c => c.UserId == userId && c.Name == newName))
                return Conflict("Já existe uma categoria com esse nome.");

            category.Name = newName;
            category.Kind = input.Kind;
            category.Essentiality = input.Essentiality;
            await _db.SaveChangesAsync();

            await _db.Transactions.Where(t => t.UserId == userId && t.CategoryId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Category, newName));

            return Ok(category);
        }

        /// <summary>Apaga a categoria; os lançamentos dela vão para Outros (ou Outras receitas).</summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var userId = User.GetUserId();
            var categories = await _categories.EnsureDefaultsAsync(userId);
            var category = categories.FirstOrDefault(c => c.Id == id);
            if (category is null)
                return NotFound();
            if (CategoryService.IsFallback(category.Name))
                return BadRequest("As categorias Outros e Outras receitas não podem ser apagadas.");

            var fallback = categories.First(c => c.Name == (category.Kind == CategoryKind.Income ? DefaultCategories.FallbackIncome : DefaultCategories.FallbackExpense));
            await _db.Transactions.Where(t => t.UserId == userId && t.CategoryId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.CategoryId, fallback.Id).SetProperty(t => t.Category, fallback.Name));

            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("rules")]
        public async Task<IActionResult> Rules()
        {
            var userId = User.GetUserId();
            await _categories.EnsureDefaultsAsync(userId);
            var rules = await (
                from r in _db.CategoryRules
                where r.UserId == userId
                join c in _db.Categories on r.CategoryId equals c.Id
                orderby c.Name, r.Pattern
                select new { r.Id, r.Pattern, r.Priority, r.CategoryId, category = c.Name })
                .ToListAsync();
            return Ok(rules);
        }

        /// <summary>Cria uma regra. Regras do usuário têm prioridade 100 e ganham das padrão.</summary>
        [HttpPost("rules")]
        public async Task<IActionResult> CreateRule(RuleInput input)
        {
            var userId = User.GetUserId();
            if (string.IsNullOrWhiteSpace(input.Pattern))
                return BadRequest("Informe o texto da regra.");
            if (!await _db.Categories.AnyAsync(c => c.Id == input.CategoryId && c.UserId == userId))
                return BadRequest("Categoria não encontrada.");

            var rule = new CategoryRule
            {
                UserId = userId,
                CategoryId = input.CategoryId,
                Pattern = input.Pattern.Trim(),
                Priority = input.Priority ?? DefaultCategories.UserRulePriority,
            };
            _db.CategoryRules.Add(rule);
            await _db.SaveChangesAsync();
            return Ok(rule);
        }

        [HttpDelete("rules/{id}")]
        public async Task<IActionResult> DeleteRule(Guid id)
        {
            var userId = User.GetUserId();
            var rule = await _db.CategoryRules.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
            if (rule is null)
                return NotFound();
            _db.CategoryRules.Remove(rule);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>Reaplica as regras aos lançamentos importados. Por padrão só mexe nos que estão em Outros.</summary>
        [HttpPost("recategorize")]
        public async Task<IActionResult> Recategorize([FromQuery] bool onlyFallback = true)
        {
            var changed = await _categories.RecategorizeAsync(User.GetUserId(), onlyFallback);
            return Ok(new { changed });
        }

        private static string? Validate(CategoryInput input)
        {
            if (string.IsNullOrWhiteSpace(input.Name))
                return "Informe o nome da categoria.";
            if (!CategoryKind.IsValid(input.Kind))
                return "Kind deve ser Expense, Income ou Ignore.";
            if (input.Essentiality is < 1 or > 5)
                return "Essentiality vai de 1 (supérfluo) a 5 (essencial).";
            return null;
        }
    }
}
