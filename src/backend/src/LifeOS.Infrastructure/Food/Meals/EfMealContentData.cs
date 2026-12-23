using LifeOS.Application.Food.Contracts;
using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Products;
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

    public async Task<IReadOnlyList<MealDish>> DishesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, bool tracked, CancellationToken ct) =>
        await (tracked ? db.MealDishes : db.MealDishes.AsNoTracking()).Where(d => d.HouseholdId == householdId && ids.Contains(d.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<MealDishUse>> DishUsesAsync(Guid householdId, IReadOnlyCollection<Guid> dishIds, CancellationToken ct) =>
        await db.MealContents.AsNoTracking().Where(c => c.HouseholdId == householdId)
            .SelectMany(c => c.Elements.Where(e => e.DishId != null && dishIds.Contains(e.DishId.Value))
                .Select(e => new MealDishUse(e.DishId!.Value, c.Id, e.Share))).ToListAsync(ct);

    public Task DeleteUnusedDishesAsync(Guid householdId, CancellationToken ct) =>
        db.MealDishes.Where(d => d.HouseholdId == householdId && !db.MealContents.Any(c => c.Elements.Any(e => e.DishId == d.Id))).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<Recipe>> LibraryRecipesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Recipes.AsNoTracking().Include(r => r.Ingredients)
            .Where(r => r.HouseholdId == householdId && r.State == Recipe.LibraryState && ids.Contains(r.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<FoodItem>> FoodsAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.FoodItems.AsNoTracking().Where(f => f.HouseholdId == householdId && ids.Contains(f.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Product>> ProductsOfFoodsAsync(Guid householdId, IReadOnlyCollection<Guid> foodIds, CancellationToken ct) =>
        await db.Products.AsNoTracking().Include(p => p.Prices)
            .Where(p => p.HouseholdId == householdId && !p.IsArchived && foodIds.Contains(p.FoodItemId)).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, string>> StoreNamesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Stores.AsNoTracking().Where(s => s.HouseholdId == householdId && ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, ct);

    public void Add(MealContent content) => db.MealContents.Add(content);

    public void Add(MealDish dish) => db.MealDishes.Add(dish);

    public void Remove(MealContent content) => db.MealContents.Remove(content);
}
