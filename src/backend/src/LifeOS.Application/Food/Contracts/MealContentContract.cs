using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Recipes;

namespace LifeOS.Application.Food.Contracts;

/// <summary>
/// The food tables a meal content needs; implemented by Infrastructure on the shared unit of work. <see cref="Add"/> and
/// <see cref="Remove"/> only stage: the caller saves once, with its own changes, so a planned meal and its content are
/// written together.
/// </summary>
public interface IMealContentData
{
    /// <summary>The household's contents with these ids, tracked for a change.</summary>
    Task<IReadOnlyList<MealContent>> TrackedAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    /// <summary>The household's contents with these ids, read only.</summary>
    Task<IReadOnlyList<MealContent>> ReadAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    /// <summary>The household's library recipes with these ids and their ingredients, archived ones included.</summary>
    Task<IReadOnlyList<Recipe>> LibraryRecipesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    /// <summary>The household's foods with these ids, archived ones included.</summary>
    Task<IReadOnlyList<FoodItem>> FoodsAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    void Add(MealContent content);
    void Remove(MealContent content);
}

/// <summary>An element as the planner sends it: <c>kind</c> recipe, food, text or choose (« À choisir »).</summary>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Role">A food role (protein, starch, vegetable, fat, seasoning, sweet); required for « À choisir ».</param>
/// <param name="Ready">« Déjà prêt » : only to heat or take out (batch, leftovers), with an optional <paramref name="ReadyNote"/>.</param>
public sealed record MealElementInput(string Kind, Guid? RecipeId = null, Guid? FoodId = null, string? Text = null, string? Role = null,
    bool Ready = false, string? ReadyNote = null);

public sealed record MealIngredientDto(string Name, decimal Quantity, string Unit);

/// <param name="Label">The recipe's or food's name when it was planned, or the free text; null for « À choisir ».</param>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Servings">The recipe's yield when it was planned.</param>
/// <param name="Ingredients">The recipe's ingredients for its whole yield, as they were when it was planned.</param>
public sealed record MealElementDto(string Kind, string? Role, Guid? RecipeId, Guid? FoodId, string? Label, string? Text, bool Ready,
    string? ReadyNote, int? Servings, IReadOnlyList<MealIngredientDto>? Ingredients);

public sealed record MealContentDto(Guid Id, IReadOnlyList<MealElementDto> Elements);

/// <summary>
/// Published contract of the Food module for the planner (ADR 0009 § 4, ADR 0035): Food owns what a planned meal is made of
/// and keeps the recipe and food snapshots. Planning keeps only the content id. A new element takes a library recipe or a food
/// that is not archived; an element whose recipe or food was already in the content keeps its snapshot, archived or not.
/// Writes are staged in the shared unit of work and saved by the caller.
/// </summary>
public sealed class MealContentContract(IMealContentData data, TimeProvider clock)
{
    /// <summary>Creates a content (<paramref name="contentId"/> null) or replaces the elements of one of the household.</summary>
    public async Task<MealContentDto> SaveAsync(Guid householdId, Guid? contentId, IReadOnlyList<MealElementInput> elements, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        MealContent content;
        if (contentId is { } id)
        {
            content = (await data.TrackedAsync(householdId, [id], ct)).SingleOrDefault()
                ?? throw new ArgumentException("Contenu du repas introuvable dans ton foyer.");
        }
        else
        {
            content = MealContent.Create(householdId, now);
            data.Add(content);
        }

        var recipeIds = elements.Where(e => e.Kind == "recipe" && e.RecipeId is not null).Select(e => e.RecipeId!.Value).ToHashSet();
        var foodIds = elements.Where(e => e.Kind == "food" && e.FoodId is not null).Select(e => e.FoodId!.Value).ToHashSet();
        var recipes = recipeIds.Count == 0 ? new Dictionary<Guid, Recipe>()
            : (await data.LibraryRecipesAsync(householdId, recipeIds, ct)).ToDictionary(r => r.Id);
        var ingredientFoodIds = recipes.Values.SelectMany(r => r.Ingredients).Select(i => i.FoodItemId);
        var allFoodIds = foodIds.Concat(ingredientFoodIds).ToHashSet();
        var foods = allFoodIds.Count == 0 ? new Dictionary<Guid, FoodItem>()
            : (await data.FoodsAsync(householdId, allFoodIds, ct)).ToDictionary(f => f.Id);

        var built = elements.Select(input => Build(content, input, recipes, foods)).ToList();
        content.Replace(built, now);
        return ToDto(content);
    }

    /// <summary>The household's contents with these ids, by id; unknown ids are left out.</summary>
    public async Task<IReadOnlyDictionary<Guid, MealContentDto>> ReadAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? new Dictionary<Guid, MealContentDto>()
            : (await data.ReadAsync(householdId, ids, ct)).ToDictionary(c => c.Id, ToDto);

    /// <summary>
    /// The current preparation text of these library recipes (ADR 0037: the calendar feed shows it), by id; a recipe without
    /// one, or no longer in the library, is left out. Unlike the ingredients, it is not snapshotted.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, string>> InstructionsAsync(Guid householdId, IReadOnlyCollection<Guid> recipeIds, CancellationToken ct) =>
        recipeIds.Count == 0 ? new Dictionary<Guid, string>()
            : (await data.LibraryRecipesAsync(householdId, recipeIds, ct)).Where(r => !string.IsNullOrWhiteSpace(r.Instructions))
                .ToDictionary(r => r.Id, r => r.Instructions!.Trim());

    /// <summary>The French label of a food role (protein → Protéine), or the code itself.</summary>
    public static string RoleLabel(string role) => FoodClassification.Roles.GetValueOrDefault(role, role);

    /// <summary>Stages the deletion of the household's contents with these ids.</summary>
    public async Task DeleteAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return;
        foreach (var content in await data.TrackedAsync(householdId, ids, ct)) data.Remove(content);
    }

    private static MealElement Build(MealContent content, MealElementInput input, Dictionary<Guid, Recipe> recipes, Dictionary<Guid, FoodItem> foods)
    {
        switch (input.Kind?.Trim())
        {
            case "recipe":
            {
                var recipeId = input.RecipeId ?? throw new ArgumentException("Un élément recette donne sa recette (recipeId).");
                if (content.ElementOfRecipe(recipeId) is { } kept) return kept.Again(input.Role, input.Ready, input.ReadyNote);
                if (!recipes.TryGetValue(recipeId, out var recipe) || recipe.IsArchived)
                    throw new ArgumentException("Recette introuvable dans la bibliothèque de ton foyer (une recette suggérée ou écartée ne se planifie pas).");
                var ingredients = recipe.Ingredients.Select(i => new MealIngredientSnapshot(
                    foods.TryGetValue(i.FoodItemId, out var food) ? food.Name : "?", i.Quantity, i.Unit));
                return MealElement.OfRecipe(recipe.Id, recipe.Name, recipe.Servings, ingredients, input.Role, input.Ready, input.ReadyNote);
            }
            case "food":
            {
                var foodId = input.FoodId ?? throw new ArgumentException("Un élément aliment donne son aliment (foodId).");
                if (content.ElementOfFood(foodId) is { } kept) return kept.Again(input.Role, input.Ready, input.ReadyNote);
                if (!foods.TryGetValue(foodId, out var food) || food.IsArchived)
                    throw new ArgumentException("Aliment introuvable dans la bibliothèque de ton foyer.");
                return MealElement.OfFood(food.Id, food.Name, input.Role, input.Ready, input.ReadyNote);
            }
            case "text":
                return MealElement.OfText(input.Text ?? "", input.Role, input.Ready, input.ReadyNote);
            case "choose":
                return MealElement.ToChoose(input.Role ?? "", input.Text, input.Ready, input.ReadyNote);
            default:
                throw new ArgumentException($"Type d'élément inconnu : {input.Kind} ({string.Join(", ", MealElement.Kinds)}).");
        }
    }

    private static MealContentDto ToDto(MealContent content) => new(content.Id, content.Elements.OrderBy(e => e.Position)
        .Select(e => new MealElementDto(e.Kind, e.Role, e.RecipeId, e.FoodItemId, e.SnapshotName ?? (e.Kind == "text" ? e.Text : null),
            e.Kind == "text" ? null : e.Text, e.Ready, e.ReadyNote, e.SnapshotServings,
            e.Kind == "recipe" ? e.SnapshotIngredients.Select(i => new MealIngredientDto(i.Name, i.Quantity, i.Unit)).ToList() : null))
        .ToList());
}
