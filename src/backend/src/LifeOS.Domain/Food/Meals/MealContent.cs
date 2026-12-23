using LifeOS.Domain.Common;
using LifeOS.Domain.Food.Foods;

namespace LifeOS.Domain.Food.Meals;

/// <summary>
/// What a planned meal is made of (ADR 0035, ADR 0049): its ordered elements, each a dish with the share eaten, a library food
/// with its quantity, a free text, or « À choisir » with a role. The Planning module owns the meal's slot (day, time, place,
/// people) and points here by id; Food owns the content and publishes it through <c>MealContentContract</c>. Editing a recipe or
/// a food never rewrites a content: a dish is a copy, a food keeps the name it had while it stays in the meal.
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
        var dishes = elements.Where(e => e.DishId is not null).Select(e => e.DishId).ToList();
        if (dishes.Distinct().Count() != dishes.Count) throw new ArgumentException("Un plat n'apparaît qu'une fois dans un repas : change plutôt la part mangée.");
        _elements.Clear();
        for (var i = 0; i < elements.Count; i++)
        {
            elements[i].Place(HouseholdId, i);
            _elements.Add(elements[i]);
        }
        UpdatedAt = now;
    }

    /// <summary>The snapshot already kept for this food, if an element of the content points to it.</summary>
    public MealElement? ElementOfFood(Guid foodId) => _elements.FirstOrDefault(e => e.FoodItemId == foodId);
}

/// <summary>
/// One element of a meal. <see cref="Kind"/> is <c>dish</c> (a <see cref="MealDish"/> and the share of it eaten here), <c>food</c>
/// (a library food, its name and its quantity), <c>text</c> (free text) or <c>choose</c> (« À choisir » : the role is set, the choice is made on the day, with
/// an optional hint in <see cref="Text"/>). « Déjà prêt » says there is nothing to do but heat or take it out (batch, leftovers).
/// </summary>
public sealed class MealElement
{
    public const int MaxTextLength = 200;
    public const int MaxReadyNoteLength = 200;
    public const int MaxEstimateNoteLength = 100;
    public const decimal MaxEstimatedCost = 1000;

    public static readonly IReadOnlyList<string> Kinds = ["dish", "food", "text", "choose"];

    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public int Position { get; private set; }
    public string Kind { get; private set; } = "text";
    /// <summary>A food role (ADR 0012), optional except for « À choisir ».</summary>
    public string? Role { get; private set; }
    public Guid? DishId { get; private set; }
    /// <summary>The part of the dish eaten at this meal, above 0 and up to 1 (the whole dish); null while nobody said it.</summary>
    public decimal? Share { get; private set; }
    public Guid? FoodItemId { get; private set; }
    /// <summary>The free text, or the hint of « À choisir ».</summary>
    public string? Text { get; private set; }
    public bool Ready { get; private set; }
    public string? ReadyNote { get; private set; }
    /// <summary>Name of the food when it was planned; a dish carries its own.</summary>
    public string? SnapshotName { get; private set; }
    /// <summary>What is eaten of a food at this meal, all present together, in <see cref="Unit"/>.</summary>
    public decimal? Quantity { get; private set; }
    /// <summary>g, ml or pièce.</summary>
    public string? Unit { get; private set; }
    /// <summary>Claude's estimate in euros, used only while the price cannot be computed.</summary>
    public decimal? EstimatedCost { get; private set; }
    /// <summary>What the estimate counted (« environ 200 g »).</summary>
    public string? EstimateNote { get; private set; }

    private MealElement() { }

    public static MealElement OfDish(Guid dishId, decimal? share, string? role, bool ready, string? readyNote)
    {
        if (share is <= 0 or > 1) throw new ArgumentException("La part mangée va de 0 (exclu) à 1 (tout le plat) : 0,5 pour la moitié.");
        return Build("dish", role, ready, readyNote, e =>
        {
            e.DishId = dishId;
            e.Share = share is { } part ? decimal.Round(part, 4) : null;
        });
    }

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

    /// <summary>Sets what is eaten and Claude's estimate; only a food is measured: a dish has its share, a free text says it in its estimate.</summary>
    public MealElement Measured(decimal? quantity, string? unit, decimal? estimatedCost, string? estimateNote)
    {
        var code = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
        if (quantity is { } amount)
        {
            if (Kind != "food") throw new ArgumentException("Une quantité va avec un aliment de la bibliothèque ; un plat donne la part mangée (share).");
            Measures.RequirePositive(amount, "Quantité positive requise.");
            if (code is null || !Measures.IngredientUnits.Contains(code))
                throw new ArgumentException("Unité de la quantité : g, ml ou pièce.");
        }
        if (estimatedCost is < 0 or > MaxEstimatedCost) throw new ArgumentException($"Prix estimé entre 0 et {MaxEstimatedCost} €.");
        Quantity = quantity;
        Unit = quantity is null ? null : code;
        EstimatedCost = estimatedCost is { } cost ? decimal.Round(cost, 2, MidpointRounding.AwayFromZero) : null;
        EstimateNote = estimatedCost is null ? null : Clean(estimateNote, MaxEstimateNoteLength, "Précision de l'estimation");
        return this;
    }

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
