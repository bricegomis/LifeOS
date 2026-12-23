using LifeOS.Domain.Food;
using LifeOS.Domain.Food.Costs;
using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Products;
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
    /// <summary>The household's active products of these foods, with their prices.</summary>
    Task<IReadOnlyList<Product>> ProductsOfFoodsAsync(Guid householdId, IReadOnlyCollection<Guid> foodIds, CancellationToken ct);
    /// <summary>The names of the household's stores with these ids.</summary>
    Task<IReadOnlyDictionary<Guid, string>> StoreNamesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    void Add(MealContent content);
    void Remove(MealContent content);
}

/// <summary>An element as the planner sends it: <c>kind</c> recipe, food, text or choose (« À choisir »).</summary>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Role">A food role (protein, starch, vegetable, fat, seasoning, sweet); required for « À choisir ».</param>
/// <param name="Ready">« Déjà prêt » : only to heat or take out (batch, leftovers), with an optional <paramref name="ReadyNote"/>.</param>
/// <param name="Quantity">What is eaten at the meal by all present: of a food in <paramref name="Unit"/> (g, ml, pièce), of a recipe in portions.</param>
/// <param name="EstimatedCost">Claude's price in euros for the element, used while it cannot be computed; <paramref name="EstimateNote"/> says what it counts.</param>
public sealed record MealElementInput(string Kind, Guid? RecipeId = null, Guid? FoodId = null, string? Text = null, string? Role = null,
    bool Ready = false, string? ReadyNote = null, decimal? Quantity = null, string? Unit = null, decimal? EstimatedCost = null,
    string? EstimateNote = null);

/// <summary>The price of an element (ADR 0047), computed on read.</summary>
/// <param name="Source">computed (quantity × the food's reference price), estimated (Claude's) or none.</param>
/// <param name="UnitPrice">For a food computed: its price per <paramref name="PerUnit"/> (kg, L or pièce), of this product in this store.</param>
/// <param name="Usual">That price is the usual product the user marked, not merely the latest typed.</param>
/// <param name="MissingPrices">The foods measured here that have no price on their unit yet.</param>
public sealed record MealElementCostDto(string Source, decimal? Amount, decimal? UnitPrice, string? PerUnit, string? ProductName, string? StoreName,
    bool Usual, IReadOnlyList<string> MissingPrices)
{
    public const string Computed = "computed";
    public const string Estimated = "estimated";
    public const string None = "none";
}

/// <summary>The price of a meal: what is computed, what is estimated, and how many elements have no price.</summary>
public sealed record MealCostDto(decimal Total, decimal Computed, decimal Estimated, int Unpriced)
{
    public static MealCostDto Of(IEnumerable<MealElementDto> elements)
    {
        var costs = elements.Select(e => e.Cost).OfType<MealElementCostDto>().ToList();
        decimal Sum(string source) => costs.Where(c => c.Source == source).Sum(c => c.Amount ?? 0);
        var (computed, estimated) = (Sum(MealElementCostDto.Computed), Sum(MealElementCostDto.Estimated));
        return new MealCostDto(computed + estimated, computed, estimated, costs.Count(c => c.Source == MealElementCostDto.None));
    }
}

public sealed record MealIngredientDto(string Name, decimal Quantity, string Unit);

/// <param name="Label">The recipe's or food's name when it was planned, or the free text; null for « À choisir ».</param>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Servings">The recipe's yield when it was planned.</param>
/// <param name="Ingredients">The recipe's ingredients for its whole yield, as they were when it was planned.</param>
public sealed record MealElementDto(string Kind, string? Role, Guid? RecipeId, Guid? FoodId, string? Label, string? Text, bool Ready,
    string? ReadyNote, int? Servings, IReadOnlyList<MealIngredientDto>? Ingredients, decimal? Quantity = null, string? Unit = null,
    decimal? EstimatedCost = null, string? EstimateNote = null, MealElementCostDto? Cost = null);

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
            : (await data.ReadAsync(householdId, ids, ct)).ToDictionary(c => c.Id, c => ToDto(c));

    /// <summary>The same contents with the price of each element (ADR 0047), at today's reference prices.</summary>
    public async Task<IReadOnlyDictionary<Guid, MealContentDto>> ReadPricedAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, MealContentDto>();
        var read = await data.ReadAsync(householdId, ids, ct);
        // Meals planned before ADR 0047 kept no food id in their snapshot: they are priced on the recipe as it is now.
        var old = read.SelectMany(c => c.Elements)
            .Where(e => e is { RecipeId: not null, Quantity: not null } && e.SnapshotIngredients.Any(i => i.FoodItemId is null))
            .Select(e => e.RecipeId!.Value).ToHashSet();
        var current = await CurrentRecipesAsync(householdId, old, ct);
        var elements = read.SelectMany(c => c.Elements).ToList();
        var costs = await CostsAsync(householdId, elements.Select(e => new Priceable(Lines(e, current), e.EstimatedCost)).ToList(), ct);
        var byElement = elements.Zip(costs).ToDictionary(x => x.First.Id, x => x.Second);
        return read.ToDictionary(c => c.Id, c => ToDto(c, byElement));
    }

    /// <summary>The prices these elements would have, in order, without saving anything (the meal window while it is edited).</summary>
    public async Task<IReadOnlyList<MealElementCostDto>> PriceAsync(Guid householdId, IReadOnlyList<MealElementInput> elements, CancellationToken ct)
    {
        if (elements.Count > MealContent.MaxElements) throw new ArgumentException($"Un repas a au plus {MealContent.MaxElements} éléments.");
        var recipes = await CurrentRecipesAsync(householdId,
            elements.Where(e => e is { Kind: "recipe", RecipeId: not null, Quantity: > 0 }).Select(e => e.RecipeId!.Value).ToHashSet(), ct);
        var foodIds = elements.Where(e => e is { Kind: "food", FoodId: not null, Quantity: > 0 }).Select(e => e.FoodId!.Value).ToHashSet();
        var foods = foodIds.Count == 0 ? [] : (await data.FoodsAsync(householdId, foodIds, ct)).ToDictionary(f => f.Id, f => f.Name);
        return await CostsAsync(householdId, elements.Select(e => new Priceable(
            e is { Kind: "food", FoodId: { } food, Quantity: > 0 and { } amount } && foods.TryGetValue(food, out var name)
                ? [new MealCostLine(food, name, amount, e.Unit ?? "")]
                : e is { Kind: "recipe", RecipeId: { } recipe, Quantity: > 0 and { } portions } && recipes.TryGetValue(recipe, out var found)
                    ? Scaled(found.Ingredients, portions, found.Servings) : [],
            e.EstimatedCost)).ToList(), ct);
    }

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
                if (content.ElementOfRecipe(recipeId) is { } kept) return Measured(kept.Again(input.Role, input.Ready, input.ReadyNote), input);
                if (!recipes.TryGetValue(recipeId, out var recipe) || recipe.IsArchived)
                    throw new ArgumentException("Recette introuvable dans la bibliothèque de ton foyer (une recette suggérée ou écartée ne se planifie pas).");
                var ingredients = recipe.Ingredients.Select(i => new MealIngredientSnapshot(
                    foods.TryGetValue(i.FoodItemId, out var food) ? food.Name : "?", i.Quantity, i.Unit, i.FoodItemId));
                return Measured(MealElement.OfRecipe(recipe.Id, recipe.Name, recipe.Servings, ingredients, input.Role, input.Ready, input.ReadyNote), input);
            }
            case "food":
            {
                var foodId = input.FoodId ?? throw new ArgumentException("Un élément aliment donne son aliment (foodId).");
                if (content.ElementOfFood(foodId) is { } kept) return Measured(kept.Again(input.Role, input.Ready, input.ReadyNote), input);
                if (!foods.TryGetValue(foodId, out var food) || food.IsArchived)
                    throw new ArgumentException("Aliment introuvable dans la bibliothèque de ton foyer.");
                return Measured(MealElement.OfFood(food.Id, food.Name, input.Role, input.Ready, input.ReadyNote), input);
            }
            case "text":
                return Measured(MealElement.OfText(input.Text ?? "", input.Role, input.Ready, input.ReadyNote), input);
            case "choose":
                return Measured(MealElement.ToChoose(input.Role ?? "", input.Text, input.Ready, input.ReadyNote), input);
            default:
                throw new ArgumentException($"Type d'élément inconnu : {input.Kind} ({string.Join(", ", MealElement.Kinds)}).");
        }
    }

    private static MealElement Measured(MealElement element, MealElementInput input) =>
        element.Measured(input.Quantity, input.Unit, input.EstimatedCost, input.EstimateNote);

    // Prices (ADR 0047)

    private sealed record RecipeNow(int Servings, IReadOnlyList<MealCostLine> Ingredients);

    private sealed record Priceable(IReadOnlyList<MealCostLine> Lines, decimal? Estimate);

    private async Task<IReadOnlyDictionary<Guid, RecipeNow>> CurrentRecipesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, RecipeNow>();
        var recipes = await data.LibraryRecipesAsync(householdId, ids, ct);
        var foods = (await data.FoodsAsync(householdId, recipes.SelectMany(r => r.Ingredients).Select(i => i.FoodItemId).ToHashSet(), ct))
            .ToDictionary(f => f.Id, f => f.Name);
        return recipes.ToDictionary(r => r.Id, r => new RecipeNow(r.Servings,
            r.Ingredients.Select(i => new MealCostLine(i.FoodItemId, foods.GetValueOrDefault(i.FoodItemId, "?"), i.Quantity, i.Unit)).ToList()));
    }

    private static IReadOnlyList<MealCostLine> Lines(MealElement element, IReadOnlyDictionary<Guid, RecipeNow> current)
    {
        if (element.Quantity is not { } quantity) return [];
        if (element.FoodItemId is { } food) return [new MealCostLine(food, element.SnapshotName ?? "?", quantity, element.Unit ?? "")];
        if (element.RecipeId is { } id && current.TryGetValue(id, out var recipe)) return Scaled(recipe.Ingredients, quantity, recipe.Servings);
        return element.SnapshotServings is { } servings && element.SnapshotIngredients.All(i => i.FoodItemId is not null)
            ? Scaled(element.SnapshotIngredients.Select(i => new MealCostLine(i.FoodItemId!.Value, i.Name, i.Quantity, i.Unit)), quantity, servings) : [];
    }

    private static List<MealCostLine> Scaled(IEnumerable<MealCostLine> ingredients, decimal portions, int servings) =>
        ingredients.Select(i => i with { Quantity = i.Quantity * portions / servings }).ToList();

    private async Task<IReadOnlyList<MealElementCostDto>> CostsAsync(Guid householdId, IReadOnlyList<Priceable> elements, CancellationToken ct)
    {
        var foodIds = elements.SelectMany(e => e.Lines).Select(l => l.FoodItemId).ToHashSet();
        var products = (foodIds.Count == 0 ? [] : await data.ProductsOfFoodsAsync(householdId, foodIds, ct)).ToLookup(p => p.FoodItemId);
        var prices = elements.Select(e => MealCostCalculator.Compute(e.Lines, products)).ToList();
        var storeIds = prices.Where(p => p.Price is not null).Select(p => p.Price!.StoreId).ToHashSet();
        var stores = storeIds.Count == 0 ? new Dictionary<Guid, string>() : await data.StoreNamesAsync(householdId, storeIds, ct);
        return prices.Zip(elements, (price, element) => price.Amount is { } amount
            ? new MealElementCostDto(MealElementCostDto.Computed, amount, price.Price is { } p ? decimal.Round(p.UnitPrice, 2, MidpointRounding.AwayFromZero) : null,
                price.Price is { } q ? Measures.BaseUnitLabel(q.Dimension) : null, price.Price?.ProductName,
                price.Price is { } s ? stores.GetValueOrDefault(s.StoreId) : null, price.IsUsual, [])
            : new MealElementCostDto(element.Estimate is null ? MealElementCostDto.None : MealElementCostDto.Estimated, element.Estimate,
                null, null, null, null, false, price.Missing)).ToList();
    }

    private static MealContentDto ToDto(MealContent content, IReadOnlyDictionary<Guid, MealElementCostDto>? costs = null) => new(content.Id, content.Elements.OrderBy(e => e.Position)
        .Select(e => new MealElementDto(e.Kind, e.Role, e.RecipeId, e.FoodItemId, e.SnapshotName ?? (e.Kind == "text" ? e.Text : null),
            e.Kind == "text" ? null : e.Text, e.Ready, e.ReadyNote, e.SnapshotServings,
            e.Kind == "recipe" ? e.SnapshotIngredients.Select(i => new MealIngredientDto(i.Name, i.Quantity, i.Unit)).ToList() : null,
            e.Quantity, e.Unit, e.EstimatedCost, e.EstimateNote, costs?.GetValueOrDefault(e.Id)))
        .ToList());
}
