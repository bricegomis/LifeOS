using LifeOS.Application.Food.Contracts;
using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Recipes;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Food.Meals;

internal sealed class EfMealContentData(LifeOSDbContext db) : IMealContentData
{
    public async Task<IReadOnlyList<MealContent>> TrackedAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.MealContents.Where(c => c.HouseholdId == householdId && ids.Contains(c.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<MealContent>> ReadAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.MealContents.AsNoTracking().Where(c => c.HouseholdId == householdId && ids.Contains(c.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Recipe>> LibraryRecipesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Recipes.AsNoTracking().Include(r => r.Ingredients)
            .Where(r => r.HouseholdId == householdId && r.State == Recipe.LibraryState && ids.Contains(r.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<FoodItem>> FoodsAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.FoodItems.AsNoTracking().Where(f => f.HouseholdId == householdId && ids.Contains(f.Id)).ToListAsync(ct);

    public void Add(MealContent content) => db.MealContents.Add(content);

    public void Remove(MealContent content) => db.MealContents.Remove(content);
}
