using System.Globalization;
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
    /// <summary>The household's dishes with these ids, tracked for a change or read only.</summary>
    Task<IReadOnlyList<MealDish>> DishesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, bool tracked, CancellationToken ct);
    /// <summary>Every content of the household holding one of these dishes, whatever its meal became.</summary>
    Task<IReadOnlyList<MealDishUse>> DishUsesAsync(Guid householdId, IReadOnlyCollection<Guid> dishIds, CancellationToken ct);
    /// <summary>Deletes at once, not staged, the household's dishes no content holds any more.</summary>
    Task DeleteUnusedDishesAsync(Guid householdId, CancellationToken ct);
    void Add(MealContent content);
    void Add(MealDish dish);
    void Remove(MealContent content);
}

/// <summary>An ingredient of a dish, for the whole dish. Without a food, <paramref name="Name"/> names one the dish already has (old meals).</summary>
public sealed record MealIngredientInput(Guid? FoodId, decimal Quantity, string Unit, string? Name = null);

/// <summary>An element as the planner sends it: <c>kind</c> dish, food, text or choose (« À choisir »).</summary>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Role">A food role (protein, starch, vegetable, fat, seasoning, sweet); required for « À choisir ».</param>
/// <param name="Ready">« Déjà prêt » : only to heat or take out (batch, leftovers), with an optional <paramref name="ReadyNote"/>.</param>
/// <param name="Quantity">Of a food: what is eaten at the meal by all present, in <paramref name="Unit"/> (g, ml, pièce).</param>
/// <param name="EstimatedCost">Claude's price in euros for the element, used while it cannot be computed; <paramref name="EstimateNote"/> says what it counts.</param>
/// <param name="DishId">A dish already planned, shared with its other meals; <paramref name="Name"/> and <paramref name="Ingredients"/> then change it for all of them.</param>
/// <param name="RecipeId">A new dish copied from this library recipe; <paramref name="Name"/> and <paramref name="Ingredients"/> replace the copy's.</param>
/// <param name="DishRef">Any label: in one proposal, the elements with the same label are one dish, described by the first.</param>
/// <param name="Share">The part of the dish eaten at this meal: 1 for the whole dish, 0.5 for half.</param>
public sealed record MealElementInput(string Kind, Guid? RecipeId = null, Guid? FoodId = null, string? Text = null, string? Role = null,
    bool Ready = false, string? ReadyNote = null, decimal? Quantity = null, string? Unit = null, decimal? EstimatedCost = null,
    string? EstimateNote = null, Guid? DishId = null, string? DishRef = null, string? Name = null,
    IReadOnlyList<MealIngredientInput>? Ingredients = null, decimal? Share = null);

/// <summary>A content holding a dish, with the share its meal eats.</summary>
public sealed record MealDishUse(Guid DishId, Guid ContentId, decimal? Share);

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

public sealed record MealIngredientDto(Guid? FoodId, string Name, decimal Quantity, string Unit);

/// <param name="RecipeId">The recipe it was copied from; null when composed for the occasion.</param>
/// <param name="Ingredients">For the whole dish, whatever the share eaten at the meal.</param>
public sealed record MealDishDto(Guid Id, string Name, Guid? RecipeId, IReadOnlyList<MealIngredientDto> Ingredients);

/// <param name="Label">The dish's name, the food's when it was planned, or the free text; null for « À choisir ».</param>
/// <param name="Text">The free text, or the hint of « À choisir ».</param>
/// <param name="Share">The part of the dish eaten at this meal (1 = the whole dish); null while nobody said it.</param>
public sealed record MealElementDto(string Kind, string? Role, Guid? FoodId, string? Label, string? Text, bool Ready,
    string? ReadyNote, MealDishDto? Dish, decimal? Share, decimal? Quantity = null, string? Unit = null,
    decimal? EstimatedCost = null, string? EstimateNote = null, MealElementCostDto? Cost = null);

/// <summary>The dishes one proposal described by a label, so that its other meals share them.</summary>
public sealed class MealDishRefs
{
    internal Dictionary<string, MealDish> Known { get; } = [];
}

public sealed record MealContentDto(Guid Id, IReadOnlyList<MealElementDto> Elements);

/// <summary>
/// Published contract of the Food module for the planner (ADR 0009 § 4, ADR 0035): Food owns what a planned meal is made of
/// and keeps the dishes and the food names. Planning keeps only the content id. A new dish or element takes a library recipe or a
/// food that is not archived; what was already there stays, archived or not. Writes are staged in the shared unit of work and
/// saved by the caller, which then calls <see cref="CleanDishesAsync"/>.
/// </summary>
public sealed class MealContentContract(IMealContentData data, TimeProvider clock)
{
    /// <summary>Creates a content (<paramref name="contentId"/> null) or replaces the elements of one of the household; returns its id.</summary>
    /// <param name="refs">The dishes already described by their label in the same proposal; completed here.</param>
    public async Task<Guid> SaveAsync(Guid householdId, Guid? contentId, IReadOnlyList<MealElementInput> elements,
        MealDishRefs? refs, CancellationToken ct)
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
        var library = await LibraryAsync(householdId, elements, true, ct);
        refs ??= new MealDishRefs();
        content.Replace(elements.Select(input => Build(householdId, content, input, library, refs, now)).ToList(), now);
        return content.Id;
    }

    /// <summary>The household's contents with these ids, by id; unknown ids are left out.</summary>
    public async Task<IReadOnlyDictionary<Guid, MealContentDto>> ReadAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, MealContentDto>();
        var read = await data.ReadAsync(householdId, ids, ct);
        var dishes = await DishesOfAsync(householdId, read, ct);
        return read.ToDictionary(c => c.Id, c => ToDto(c, dishes));
    }

    /// <summary>The same contents with the price of each element (ADR 0047), at today's reference prices.</summary>
    public async Task<IReadOnlyDictionary<Guid, MealContentDto>> ReadPricedAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, MealContentDto>();
        var read = await data.ReadAsync(householdId, ids, ct);
        var dishes = await DishesOfAsync(householdId, read, ct);
        var recipes = await RecipesOfOldDishesAsync(householdId, dishes.Values, ct);
        var elements = read.SelectMany(c => c.Elements).ToList();
        var costs = await CostsAsync(householdId, elements.Select(e => new Priceable(
            e is { FoodItemId: { } food, Quantity: { } quantity } ? [new MealCostLine(food, e.SnapshotName ?? "?", quantity, e.Unit ?? "")]
                : e.DishId is { } dish && dishes.TryGetValue(dish, out var found) ? Shared(LinesOf(found, recipes), e.Share) : [],
            e.EstimatedCost)).ToList(), ct);
        var byElement = elements.Zip(costs).ToDictionary(x => x.First.Id, x => x.Second);
        return read.ToDictionary(c => c.Id, c => ToDto(c, dishes, byElement));
    }

    /// <summary>The prices these elements would have, in order, without saving anything (the meal window while it is edited).</summary>
    public async Task<IReadOnlyList<MealElementCostDto>> PriceAsync(Guid householdId, IReadOnlyList<MealElementInput> elements, CancellationToken ct)
    {
        if (elements.Count > MealContent.MaxElements) throw new ArgumentException($"Un repas a au plus {MealContent.MaxElements} éléments.");
        var library = await LibraryAsync(householdId, elements, false, ct);
        var recipes = await RecipesOfOldDishesAsync(householdId, library.Dishes.Values, ct);
        IReadOnlyList<MealCostLine> Food(Guid? id, decimal? quantity, string? unit) =>
            id is { } food && quantity is > 0 and { } amount && library.Foods.TryGetValue(food, out var found)
                ? [new MealCostLine(food, found.Name, amount, unit ?? "")] : [];
        IReadOnlyList<MealCostLine> Dish(MealElementInput e)
        {
            if (e.Ingredients is { } given)
            {
                var lines = given.SelectMany(i => Food(i.FoodId, i.Quantity, i.Unit)).ToList();
                return lines.Count == given.Count ? lines : [];
            }
            if (e.DishId is { } id) return library.Dishes.TryGetValue(id, out var dish) ? LinesOf(dish, recipes) : [];
            return e.RecipeId is { } recipe && library.Recipes.TryGetValue(recipe, out var found)
                ? found.Ingredients.SelectMany(i => Food(i.FoodItemId, i.Quantity, i.Unit)).ToList() : [];
        }
        return await CostsAsync(householdId, elements.Select(e => new Priceable(
            e.Kind == "food" ? Food(e.FoodId, e.Quantity, e.Unit) : e.Kind == "dish" ? Shared(Dish(e), e.Share) : [], e.EstimatedCost)).ToList(), ct);
    }

    /// <summary>Who holds these dishes: the planner tells which of their meals still count.</summary>
    public async Task<IReadOnlyList<MealDishUse>> DishUsesAsync(Guid householdId, IReadOnlyCollection<Guid> dishIds, CancellationToken ct) =>
        dishIds.Count == 0 ? [] : await data.DishUsesAsync(householdId, dishIds, ct);

    /// <summary>Deletes the dishes no meal holds any more; called once the caller's changes are saved.</summary>
    public Task CleanDishesAsync(Guid householdId, CancellationToken ct) => data.DeleteUnusedDishesAsync(householdId, ct);

    /// <summary>What lists and calendars show, names only (ADR 0049): « Lasagnes », and the count of a food in pieces, « Clémentine × 3 ».</summary>
    public static string ShownName(MealElementDto element) => element is { Label.Length: > 0, Quantity: { } count, Unit: Measures.Piece }
        ? $"{element.Label}\u00a0×\u00a0{count.ToString("0.##", CultureInfo.GetCultureInfo("fr-FR"))}" : element.Label ?? "";

    /// <summary>« la moitié du plat », as the app says it; empty while nobody said the share.</summary>
    public static string ShareLabel(decimal? share) => share switch
    {
        null => "",
        0.25m => "un quart du plat",
        0.5m => "la moitié du plat",
        0.75m => "les trois quarts du plat",
        1m => "tout le plat",
        { } part => $"{decimal.Round(part * 100):0} % du plat",
    };

    /// <summary>The French label of a food role (protein → Protéine), or the code itself.</summary>
    public static string RoleLabel(string role) => FoodClassification.Roles.GetValueOrDefault(role, role);

    /// <summary>Stages the deletion of the household's contents with these ids.</summary>
    public async Task DeleteAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return;
        foreach (var content in await data.TrackedAsync(householdId, ids, ct)) data.Remove(content);
    }

    private sealed record Library(IReadOnlyDictionary<Guid, MealDish> Dishes, IReadOnlyDictionary<Guid, Recipe> Recipes, IReadOnlyDictionary<Guid, FoodItem> Foods);

    /// <summary>The household's dishes, recipes and foods these elements name; what is not the household's is simply not there.</summary>
    private async Task<Library> LibraryAsync(Guid householdId, IReadOnlyList<MealElementInput> elements, bool tracked, CancellationToken ct)
    {
        var dishInputs = elements.Where(e => e.Kind == "dish").ToList();
        var dishIds = dishInputs.Select(e => e.DishId).OfType<Guid>().ToHashSet();
        var recipeIds = dishInputs.Where(e => e.DishId is null).Select(e => e.RecipeId).OfType<Guid>().ToHashSet();
        var dishes = dishIds.Count == 0 ? [] : (await data.DishesAsync(householdId, dishIds, tracked, ct)).ToDictionary(d => d.Id);
        var recipes = recipeIds.Count == 0 ? [] : (await data.LibraryRecipesAsync(householdId, recipeIds, ct)).ToDictionary(r => r.Id);
        var foodIds = elements.Where(e => e.Kind == "food").Select(e => e.FoodId)
            .Concat(dishInputs.SelectMany(e => e.Ingredients ?? []).Select(i => i.FoodId)).OfType<Guid>()
            .Concat(recipes.Values.SelectMany(r => r.Ingredients).Select(i => i.FoodItemId)).ToHashSet();
        var foods = foodIds.Count == 0 ? [] : (await data.FoodsAsync(householdId, foodIds, ct)).ToDictionary(f => f.Id);
        return new Library(dishes, recipes, foods);
    }

    private MealElement Build(Guid householdId, MealContent content, MealElementInput input, Library library, MealDishRefs refs, DateTimeOffset now)
    {
        switch (input.Kind?.Trim())
        {
            case "dish":
                return Measured(MealElement.OfDish(DishOf(householdId, input, library, refs, now).Id, input.Share, input.Role, input.Ready, input.ReadyNote), input);
            case "food":
            {
                var foodId = input.FoodId ?? throw new ArgumentException("Un élément aliment donne son aliment (foodId).");
                var name = content.ElementOfFood(foodId)?.SnapshotName ?? ActiveFood(foodId, library).Name;
                return Measured(MealElement.OfFood(foodId, name, input.Role, input.Ready, input.ReadyNote), input);
            }
            case "text":
                return Measured(MealElement.OfText(input.Text ?? "", input.Role, input.Ready, input.ReadyNote), input);
            case "choose":
                return Measured(MealElement.ToChoose(input.Role ?? "", input.Text, input.Ready, input.ReadyNote), input);
            default:
                throw new ArgumentException($"Type d'élément inconnu : {input.Kind} ({string.Join(", ", MealElement.Kinds)}).");
        }
    }

    private MealDish DishOf(Guid householdId, MealElementInput input, Library library, MealDishRefs refs, DateTimeOffset now)
    {
        var label = string.IsNullOrWhiteSpace(input.DishRef) ? null : input.DishRef.Trim();
        if (input.DishId is { } id)
        {
            if (!library.Dishes.TryGetValue(id, out var dish)) throw new ArgumentException("Plat introuvable dans ton foyer.");
            if (input.Name is not null || input.Ingredients is not null)
                dish.Change(input.Name ?? dish.Name, input.Ingredients is { } changed ? Ingredients(changed, dish, library) : dish.Ingredients, now);
            return dish;
        }
        if (label is not null && refs.Known.TryGetValue(label, out var known)) return known;
        Recipe? recipe = null;
        if (input.RecipeId is { } recipeId && (!library.Recipes.TryGetValue(recipeId, out recipe) || recipe.IsArchived))
            throw new ArgumentException("Recette introuvable dans la bibliothèque de ton foyer (une recette suggérée ou écartée ne se planifie pas).");
        if (recipe is null && (string.IsNullOrWhiteSpace(input.Name) || input.Ingredients is null))
            throw new ArgumentException("Un plat donne sa recette (recipeId), un plat déjà prévu (dishId), ou son nom (name) et ses ingrédients (ingredients).");
        var ingredients = input.Ingredients is { } given ? Ingredients(given, null, library)
            : recipe!.Ingredients.Select(i => new MealIngredientSnapshot(library.Foods.GetValueOrDefault(i.FoodItemId)?.Name ?? "?", i.Quantity, i.Unit, i.FoodItemId)).ToList();
        var created = MealDish.Create(householdId, recipe?.Id, string.IsNullOrWhiteSpace(input.Name) ? recipe!.Name : input.Name, ingredients, now);
        data.Add(created);
        if (label is not null) refs.Known[label] = created;
        return created;
    }

    /// <summary>An ingredient the dish or its recipe already has stays, archived or not; another one is an active food.</summary>
    private static List<MealIngredientSnapshot> Ingredients(IReadOnlyList<MealIngredientInput> inputs, MealDish? dish, Library library) => inputs.Select(input =>
    {
        var kept = dish?.Ingredients.FirstOrDefault(i => input.FoodId is { } id ? i.FoodItemId == id : i.FoodItemId is null && i.Name == input.Name);
        if (kept is null && input.FoodId is null) throw new ArgumentException("Un ingrédient est un aliment de la bibliothèque (foodId).");
        var inRecipe = library.Recipes.Values.Any(r => r.Ingredients.Any(i => i.FoodItemId == input.FoodId));
        var name = kept?.Name ?? (inRecipe && library.Foods.TryGetValue(input.FoodId!.Value, out var food) ? food.Name : ActiveFood(input.FoodId!.Value, library).Name);
        return new MealIngredientSnapshot(name, input.Quantity, input.Unit?.Trim() ?? "", input.FoodId);
    }).ToList();

    private static FoodItem ActiveFood(Guid id, Library library) => library.Foods.TryGetValue(id, out var food) && !food.IsArchived ? food
        : throw new ArgumentException("Aliment introuvable dans la bibliothèque de ton foyer.");

    private static MealElement Measured(MealElement element, MealElementInput input) =>
        element.Measured(input.Quantity, input.Unit, input.EstimatedCost, input.EstimateNote);

    private async Task<IReadOnlyDictionary<Guid, MealDish>> DishesOfAsync(Guid householdId, IReadOnlyList<MealContent> contents, CancellationToken ct)
    {
        var ids = contents.SelectMany(c => c.Elements).Select(e => e.DishId).OfType<Guid>().ToHashSet();
        return ids.Count == 0 ? new Dictionary<Guid, MealDish>() : (await data.DishesAsync(householdId, ids, false, ct)).ToDictionary(d => d.Id);
    }

    // Prices (ADR 0047)

    private sealed record Priceable(IReadOnlyList<MealCostLine> Lines, decimal? Estimate);

    private static bool LacksFoods(MealDish dish) => dish.Ingredients.Any(i => i.FoodItemId is null);

    /// <summary>
    /// Dishes planned before ADR 0047 know no food: while nobody changed them, they are priced on their recipe as it is now.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<MealCostLine>>> RecipesOfOldDishesAsync(Guid householdId, IEnumerable<MealDish> dishes, CancellationToken ct)
    {
        var ids = dishes.Where(d => LacksFoods(d) && !d.IsEdited).Select(d => d.RecipeId).OfType<Guid>().ToHashSet();
        if (ids.Count == 0) return new Dictionary<Guid, IReadOnlyList<MealCostLine>>();
        var recipes = await data.LibraryRecipesAsync(householdId, ids, ct);
        var foods = (await data.FoodsAsync(householdId, recipes.SelectMany(r => r.Ingredients).Select(i => i.FoodItemId).ToHashSet(), ct))
            .ToDictionary(f => f.Id, f => f.Name);
        return recipes.ToDictionary(r => r.Id, r => (IReadOnlyList<MealCostLine>)
            r.Ingredients.Select(i => new MealCostLine(i.FoodItemId, foods.GetValueOrDefault(i.FoodItemId, "?"), i.Quantity, i.Unit)).ToList());
    }

    /// <summary>The foods of the whole dish; none when one of them is unknown, so that a partial price never passes for the price.</summary>
    private static IReadOnlyList<MealCostLine> LinesOf(MealDish dish, IReadOnlyDictionary<Guid, IReadOnlyList<MealCostLine>> recipes) =>
        !LacksFoods(dish) ? dish.Ingredients.Select(i => new MealCostLine(i.FoodItemId!.Value, i.Name, i.Quantity, i.Unit)).ToList()
            : !dish.IsEdited && dish.RecipeId is { } id ? recipes.GetValueOrDefault(id, []) : [];

    /// <summary>What the meal eats of the dish; nothing to price while nobody said the share.</summary>
    private static IReadOnlyList<MealCostLine> Shared(IReadOnlyList<MealCostLine> dish, decimal? share) =>
        share is > 0 and <= 1 and { } part ? dish.Select(l => l with { Quantity = l.Quantity * part }).ToList() : [];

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

    private static MealContentDto ToDto(MealContent content, IReadOnlyDictionary<Guid, MealDish> dishes,
        IReadOnlyDictionary<Guid, MealElementCostDto>? costs = null) => new(content.Id, content.Elements.OrderBy(e => e.Position).Select(e =>
        {
            var dish = e.DishId is { } id ? dishes.GetValueOrDefault(id) : null;
            return new MealElementDto(e.Kind, e.Role, e.FoodItemId, dish?.Name ?? e.SnapshotName ?? (e.Kind == "text" ? e.Text : null),
                e.Kind == "text" ? null : e.Text, e.Ready, e.ReadyNote,
                dish is null ? null : new MealDishDto(dish.Id, dish.Name, dish.RecipeId,
                    dish.Ingredients.Select(i => new MealIngredientDto(i.FoodItemId, i.Name, i.Quantity, i.Unit)).ToList()),
                e.Share, e.Quantity, e.Unit, e.EstimatedCost, e.EstimateNote, costs?.GetValueOrDefault(e.Id));
        }).ToList());
}
