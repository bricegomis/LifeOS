using LifeOS.Domain.Common;
using LifeOS.Domain.Food.Foods;

namespace LifeOS.Domain.Food.Meals;

/// <summary>
/// What a planned meal is made of (ADR 0035): its ordered elements, each a library recipe or food with its snapshot, a free
/// text, or « À choisir » with a role. The Planning module owns the meal's slot (day, time, place, people) and points here by
/// id; Food owns the content and publishes it through <c>MealContentContract</c>. Editing a recipe or a food never rewrites a
/// content: the snapshot is taken when the element is first set and kept while the same recipe or food stays.
/// </summary>
public sealed class MealContent : Entity
{
    public const int MaxElements = 12;

    private readonly List<MealElement> _elements = [];

    public Guid HouseholdId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<MealElement> Elements => _elements;

    private MealContent() { }

    public static MealContent Create(Guid householdId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        return new MealContent { Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = now, UpdatedAt = now };
    }

    /// <summary>Replaces the elements, in order. Snapshots come with each element, already taken by the caller.</summary>
    public void Replace(IReadOnlyList<MealElement> elements, DateTimeOffset now)
    {
        if (elements.Count == 0) throw new ArgumentException("Un repas a au moins un élément, sinon il est « Rien à prévoir ».");
        if (elements.Count > MaxElements) throw new ArgumentException($"Un repas a au plus {MaxElements} éléments.");
        _elements.Clear();
        for (var i = 0; i < elements.Count; i++)
        {
            elements[i].Place(HouseholdId, i);
            _elements.Add(elements[i]);
        }
        UpdatedAt = now;
    }

    /// <summary>The snapshot already kept for this recipe, if an element of the content points to it.</summary>
    public MealElement? ElementOfRecipe(Guid recipeId) => _elements.FirstOrDefault(e => e.RecipeId == recipeId);

    /// <summary>The snapshot already kept for this food, if an element of the content points to it.</summary>
    public MealElement? ElementOfFood(Guid foodId) => _elements.FirstOrDefault(e => e.FoodItemId == foodId);
}

/// <summary>An ingredient as the recipe had it when the meal was planned: food name, quantity for the whole yield, unit.</summary>
public sealed record MealIngredientSnapshot(string Name, decimal Quantity, string Unit);

/// <summary>
/// One element of a meal. <see cref="Kind"/> is <c>recipe</c> (a library recipe and its snapshot), <c>food</c> (a library food
/// and its name), <c>text</c> (free text) or <c>choose</c> (« À choisir » : the role is set, the choice is made on the day, with
/// an optional hint in <see cref="Text"/>). « Déjà prêt » says there is nothing to do but heat or take it out (batch, leftovers).
/// </summary>
public sealed class MealElement
{
    public const int MaxTextLength = 200;
    public const int MaxReadyNoteLength = 200;

    public static readonly IReadOnlyList<string> Kinds = ["recipe", "food", "text", "choose"];

    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public int Position { get; private set; }
    public string Kind { get; private set; } = "text";
    /// <summary>A food role (ADR 0012), optional except for « À choisir ».</summary>
    public string? Role { get; private set; }
    public Guid? RecipeId { get; private set; }
    public Guid? FoodItemId { get; private set; }
    /// <summary>The free text, or the hint of « À choisir ».</summary>
    public string? Text { get; private set; }
    public bool Ready { get; private set; }
    public string? ReadyNote { get; private set; }
    /// <summary>Name of the recipe or food when it was planned.</summary>
    public string? SnapshotName { get; private set; }
    /// <summary>The recipe's yield when it was planned.</summary>
    public int? SnapshotServings { get; private set; }
    public List<MealIngredientSnapshot> SnapshotIngredients { get; private set; } = [];

    private MealElement() { }

    public static MealElement OfRecipe(Guid recipeId, string name, int servings, IEnumerable<MealIngredientSnapshot> ingredients,
        string? role, bool ready, string? readyNote) =>
        Build("recipe", role, ready, readyNote, e =>
        {
            e.RecipeId = recipeId;
            e.SnapshotName = name;
            e.SnapshotServings = servings;
            e.SnapshotIngredients = ingredients.ToList();
        });

    public static MealElement OfFood(Guid foodId, string name, string? role, bool ready, string? readyNote) =>
        Build("food", role, ready, readyNote, e =>
        {
            e.FoodItemId = foodId;
            e.SnapshotName = name;
        });

    public static MealElement OfText(string text, string? role, bool ready, string? readyNote) =>
        Build("text", role, ready, readyNote, e =>
            e.Text = Clean(text, MaxTextLength, "Texte") ?? throw new ArgumentException("Un élément en texte libre a un texte."));

    public static MealElement ToChoose(string role, string? hint, bool ready, string? readyNote)
    {
        if (string.IsNullOrWhiteSpace(role)) throw new ArgumentException("« À choisir » fixe un rôle (protéine, féculent, légume…).");
        return Build("choose", role, ready, readyNote, e => e.Text = Clean(hint, MaxTextLength, "Indication"));
    }

    /// <summary>A copy of this element keeping its snapshot, with the role and « Déjà prêt » given now.</summary>
    public MealElement Again(string? role, bool ready, string? readyNote) =>
        Build(Kind, role, ready, readyNote, e =>
        {
            e.RecipeId = RecipeId;
            e.FoodItemId = FoodItemId;
            e.Text = Text;
            e.SnapshotName = SnapshotName;
            e.SnapshotServings = SnapshotServings;
            e.SnapshotIngredients = SnapshotIngredients.ToList();
        });

    internal void Place(Guid householdId, int position)
    {
        HouseholdId = householdId;
        Position = position;
    }

    private static MealElement Build(string kind, string? role, bool ready, string? readyNote, Action<MealElement> fill)
    {
        var code = string.IsNullOrWhiteSpace(role) ? null : role.Trim();
        if (code is not null && !FoodClassification.Roles.ContainsKey(code))
            throw new ArgumentException($"Rôle inconnu : {code} ({string.Join(", ", FoodClassification.Roles.Keys)}).");
        var element = new MealElement
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Role = code,
            Ready = ready,
            ReadyNote = ready ? Clean(readyNote, MaxReadyNoteLength, "Précision de « Déjà prêt »") : null,
        };
        fill(element);
        return element;
    }

    private static string? Clean(string? value, int max, string what)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > max) throw new ArgumentException($"{what} : {max} caractères au plus.");
        return text;
    }
}
