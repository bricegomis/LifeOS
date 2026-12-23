using LifeOS.Domain.Common;

namespace LifeOS.Domain.Food.Meals;

/// <summary>
/// An ingredient of a dish: the food's name when it was added, the quantity for the whole dish, its unit, and the food to price it
/// (null only in the dishes of meals planned before ADR 0047).
/// </summary>
public sealed record MealIngredientSnapshot(string Name, decimal Quantity, string Unit, Guid? FoodItemId = null);

/// <summary>
/// A dish cooked for one or several planned meals (ADR 0049): its name and its ingredients for the whole dish. It is a copy of a
/// library recipe, or composed for the occasion; changing it never changes the recipe, nor the reverse. Each meal points to it with
/// the share it eats, so a dish cooked once and eaten twice is one row, and doubling it doubles it for both meals.
/// </summary>
public sealed class MealDish : Entity
{
    public const int MaxNameLength = 200;
    public const int MaxIngredients = 40;
    public const decimal MaxQuantity = 1_000_000;

    public Guid HouseholdId { get; private set; }
    public string Name { get; private set; } = "";
    /// <summary>The recipe it was copied from, for its preparation; null for a dish composed for the occasion.</summary>
    public Guid? RecipeId { get; private set; }
    public List<MealIngredientSnapshot> Ingredients { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>Its ingredients were changed since it was first planned.</summary>
    public bool IsEdited => UpdatedAt != CreatedAt;

    private MealDish() { }

    public static MealDish Create(Guid householdId, Guid? recipeId, string name, IEnumerable<MealIngredientSnapshot> ingredients, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var dish = new MealDish { Id = Guid.NewGuid(), HouseholdId = householdId, RecipeId = recipeId, CreatedAt = now };
        dish.Apply(name, ingredients.ToList());
        dish.UpdatedAt = now;
        return dish;
    }

    /// <summary>Changes the dish for every meal that shares it; the same name and ingredients change nothing.</summary>
    public void Change(string name, IReadOnlyList<MealIngredientSnapshot> ingredients, DateTimeOffset now)
    {
        if (name.Trim() == Name && ingredients.SequenceEqual(Ingredients)) return;
        Apply(name, ingredients.ToList());
        UpdatedAt = now;
    }

    private void Apply(string name, List<MealIngredientSnapshot> ingredients)
    {
        var text = name?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxNameLength) throw new ArgumentException($"Un plat a un nom ({MaxNameLength} caractères au plus).");
        if (ingredients.Count > MaxIngredients) throw new ArgumentException($"Un plat a au plus {MaxIngredients} ingrédients.");
        foreach (var ingredient in ingredients)
        {
            Measures.RequirePositive(ingredient.Quantity, "Quantité positive requise.");
            if (ingredient.Quantity > MaxQuantity) throw new ArgumentException("Quantité trop grande.");
            if (!Measures.IngredientUnits.Contains(ingredient.Unit)) throw new ArgumentException("Unité de la quantité : g, ml ou pièce.");
        }
        Name = text;
        Ingredients = ingredients;
    }
}
