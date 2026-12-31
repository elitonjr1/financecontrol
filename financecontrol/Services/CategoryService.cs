using FinanceControl.Data;
using FinanceControl.Domain.Categorization;
using FinanceControl.Models;
using Microsoft.EntityFrameworkCore;

namespace FinanceControl.Services
{
    public sealed record UserCategorizer(Categorizer Categorizer, IReadOnlyDictionary<string, Category> ByName)
    {
        /// <summary>Categoria do lançamento, caindo em "Outros" ou "Outras receitas" quando nenhuma regra casa.</summary>
        public Category Resolve(string description, decimal signedAmount)
        {
            var name = Categorizer.Categorize(description);
            if (name is not null && ByName.TryGetValue(name, out var category))
                return category;

            return ByName[signedAmount < 0 ? DefaultCategories.FallbackExpense : DefaultCategories.FallbackIncome];
        }
    }

    public class CategoryService
    {
        private readonly FinancasDbContext _db;

        public CategoryService(FinancasDbContext db) => _db = db;

        /// <summary>
        /// Cria as categorias e regras padrão na primeira vez. Depois disso só garante
        /// que as duas categorias de reserva ("Outros" e "Outras receitas") existam.
        /// </summary>
        public async Task<List<Category>> EnsureDefaultsAsync(Guid userId)
        {
            var categories = await _db.Categories.Where(c => c.UserId == userId).ToListAsync();

            if (categories.Count == 0)
            {
                foreach (var d in DefaultCategories.All)
                {
                    var category = new Category { UserId = userId, Name = d.Name, Kind = d.Kind, Essentiality = d.Essentiality };
                    categories.Add(category);
                    _db.Categories.Add(category);
                    _db.CategoryRules.AddRange(d.Patterns.Select(p => new CategoryRule
                    {
                        UserId = userId,
                        CategoryId = category.Id,
                        Pattern = p,
                        Priority = d.Priority,
                    }));
                }
                await _db.SaveChangesAsync();
                return categories;
            }

            var changed = false;
            foreach (var (name, kind) in new[] { (DefaultCategories.FallbackExpense, CategoryKind.Expense), (DefaultCategories.FallbackIncome, CategoryKind.Income) })
            {
                if (categories.Any(c => c.Name == name))
                    continue;
                var category = new Category { UserId = userId, Name = name, Kind = kind, Essentiality = Essentiality.Medium };
                categories.Add(category);
                _db.Categories.Add(category);
                changed = true;
            }
            if (changed)
                await _db.SaveChangesAsync();

            return categories;
        }

        public async Task<UserCategorizer> BuildCategorizerAsync(Guid userId)
        {
            var categories = await EnsureDefaultsAsync(userId);
            var byId = categories.ToDictionary(c => c.Id);

            var rules = await _db.CategoryRules.Where(r => r.UserId == userId).ToListAsync();
            var definitions = rules
                .Where(r => byId.ContainsKey(r.CategoryId))
                .Select(r => new CategoryRuleDefinition(r.Pattern, byId[r.CategoryId].Name, r.Priority));

            return new UserCategorizer(new Categorizer(definitions), categories.ToDictionary(c => c.Name));
        }

        public static bool IsFallback(string name) =>
            name == DefaultCategories.FallbackExpense || name == DefaultCategories.FallbackIncome;

        /// <summary>
        /// Reaplica as regras aos lançamentos importados. Com onlyFallback, mexe só nos
        /// que estão em "Outros"/"Outras receitas", para não desfazer correções manuais.
        /// </summary>
        public async Task<int> RecategorizeAsync(Guid userId, bool onlyFallback)
        {
            var categorizer = await BuildCategorizerAsync(userId);
            var fallbackIds = categorizer.ByName.Values.Where(c => IsFallback(c.Name)).Select(c => c.Id).ToList();

            var query = _db.Transactions.Where(t => t.UserId == userId && t.ExternalId != null);
            if (onlyFallback)
                query = query.Where(t => t.CategoryId == null || fallbackIds.Contains(t.CategoryId.Value));

            var transactions = await query.ToListAsync();
            var changed = 0;
            foreach (var t in transactions)
            {
                var signed = t.Type == "Expense" ? -t.Amount : t.Amount;
                var category = categorizer.Resolve(t.Description, signed);
                if (t.CategoryId == category.Id)
                    continue;
                t.CategoryId = category.Id;
                t.Category = category.Name;
                changed++;
            }

            await _db.SaveChangesAsync();
            return changed;
        }
    }
}
