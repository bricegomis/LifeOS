using LifeOS.Domain.Common;

namespace LifeOS.Domain.Food.Recipes;

/// <summary>
/// A library preparation: ingredients picked among the household's foods, a yield in
/// servings, optional instructions, duration, tags and image. It never references a product or brand.
/// A recipe suggested by Claude (ADR 0030) waits in <see cref="SuggestedState"/> until the user accepts it into the
/// library or rejects it with a reason; only a library recipe is archived, reviewed or published to the planner.
/// </summary>
public sealed class Recipe : Entity
{
    public const int MaxNameLength = 200;
    public const int MaxInstructionsLength = 10000;
    public const int MaxTags = 20;
    public const int MaxTagLength = 50;
    /// <summary>Tags are stored joined by this character, so a tag cannot contain it.</summary>
    public const char TagSeparator = '|';
    public const int MaxReasonLength = 1000;
    public const int MaxRejectReasonLength = 500;
    public const int MaxSuggestedFor = 20;
    public const string LibraryState = "library";
    public const string SuggestedState = "suggested";
    public const string RejectedState = "rejected";
    public static readonly IReadOnlyList<string> States = [LibraryState, SuggestedState, RejectedState];

    public Guid HouseholdId { get; private set; }
    public bool IsArchived { get; private set; }
    public string Name { get; private set; } = "";
    public int Servings { get; private set; }
    public int DurationMinutes { get; private set; }
    public string? Instructions { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public string? ImagePath { get; private set; }
    public string? ImageContentType { get; private set; }
    public bool HasImage => ImagePath is not null;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<RecipeIngredient> Ingredients { get; private set; } = [];
    /// <summary>library, suggested or rejected.</summary>
    public string State { get; private set; } = LibraryState;
    /// <summary>Why Claude suggests it; kept once accepted (« Proposée par Claude le … »).</summary>
    public string? SuggestionReason { get; private set; }
    public DateOnly? SuggestedOn { get; private set; }
    /// <summary>The household profiles the suggestion is meant for, checked by the caller.</summary>
    public List<Guid> SuggestedFor { get; private set; } = [];
    public string? RejectReason { get; private set; }
    public DateOnly? RejectedOn { get; private set; }
    public bool IsInLibrary => State == LibraryState;

    private Recipe() { }

    public static Recipe Create(Guid householdId, string name, int servings, int durationMinutes,
        IEnumerable<string>? tags = null, string? instructions = null, DateTimeOffset? now = null)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Une recette appartient à un foyer.");
        var timestamp = now ?? DateTimeOffset.UtcNow;
        var recipe = new Recipe { Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = timestamp };
        recipe.Apply(name, servings, durationMinutes, tags ?? [], instructions, timestamp);
        return recipe;
    }

    /// <summary>Partial update: a null argument leaves the field unchanged; a blank instruction clears it.</summary>
    public void Update(string? name = null, int? servings = null, int? durationMinutes = null,
        IEnumerable<string>? tags = null, string? instructions = null, DateTimeOffset? now = null) =>
        Apply(name ?? Name, servings ?? Servings, durationMinutes ?? DurationMinutes, tags ?? Tags,
            instructions ?? Instructions, now ?? DateTimeOffset.UtcNow);

    public RecipeIngredient AddIngredient(Guid foodItemId, decimal quantity, string unit, DateTimeOffset? now = null)
    {
        var ingredient = RecipeIngredient.Create(Id, foodItemId, quantity, unit);
        Ingredients.Add(ingredient);
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return ingredient;
    }

    /// <summary>Returns false when the ingredient is not part of this recipe.</summary>
    public bool UpdateIngredient(Guid ingredientId, decimal quantity, string unit, DateTimeOffset? now = null)
    {
        var ingredient = Ingredients.SingleOrDefault(i => i.Id == ingredientId);
        if (ingredient is null) return false;
        ingredient.Update(quantity, unit);
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return true;
    }

    /// <summary>Returns false when the ingredient is not part of this recipe.</summary>
    public bool RemoveIngredient(Guid ingredientId, DateTimeOffset? now = null)
    {
        var ingredient = Ingredients.SingleOrDefault(i => i.Id == ingredientId);
        if (ingredient is null) return false;
        Ingredients.Remove(ingredient);
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
        return true;
    }

    public void SetImage(string imagePath, string imageContentType)
    {
        Images.Validate(imagePath, imageContentType);
        ImagePath = imagePath;
        ImageContentType = imageContentType;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void RemoveImage()
    {
        ImagePath = null;
        ImageContentType = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Marks a new recipe as Claude's suggestion, waiting for the user's answer.</summary>
    public void Suggest(string reason, IEnumerable<Guid>? profiles, DateOnly today, DateTimeOffset? now = null)
    {
        if (Ingredients.Count == 0) throw new ArgumentException("Une recette suggérée a ses ingrédients.");
        var cleanReason = reason?.Trim();
        if (string.IsNullOrEmpty(cleanReason)) throw new ArgumentException("Une suggestion dit pourquoi elle est proposée.");
        if (cleanReason.Length > MaxReasonLength)
            throw new ArgumentException($"La raison ne peut pas dépasser {MaxReasonLength} caractères.");
        var cleanProfiles = (profiles ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
        if (cleanProfiles.Count > MaxSuggestedFor) throw new ArgumentException($"Une suggestion vise {MaxSuggestedFor} profils au plus.");
        State = SuggestedState;
        SuggestionReason = cleanReason;
        SuggestedOn = today;
        SuggestedFor = cleanProfiles;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    /// <summary>Puts a suggested or rejected recipe in the library; the reason and day of the suggestion stay.</summary>
    public void Accept(DateTimeOffset? now = null)
    {
        if (IsInLibrary) throw new ArgumentException("Cette recette est déjà dans la bibliothèque.");
        State = LibraryState;
        RejectReason = null;
        RejectedOn = null;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    /// <summary>Rejects a suggestion, with an optional reason Claude reads before suggesting again.</summary>
    public void Reject(string? reason, DateOnly today, DateTimeOffset? now = null)
    {
        if (State != SuggestedState) throw new ArgumentException("Seule une recette suggérée s'écarte.");
        var cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (cleanReason?.Length > MaxRejectReasonLength)
            throw new ArgumentException($"La raison ne peut pas dépasser {MaxRejectReasonLength} caractères.");
        State = RejectedState;
        RejectReason = cleanReason;
        RejectedOn = today;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    public void Archive(DateTimeOffset? now = null)
    {
        if (!IsInLibrary) throw new ArgumentException("Seule une recette de la bibliothèque s'archive ; une suggestion s'écarte.");
        IsArchived = true;
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }

    private void Apply(string name, int servings, int durationMinutes, IEnumerable<string> tags,
        string? instructions, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
            throw new ArgumentException($"Nom de recette requis ({MaxNameLength} caractères maximum).");
        if (servings <= 0) throw new ArgumentException("Le rendement doit être d'au moins une portion.");
        if (durationMinutes < 0) throw new ArgumentException("La durée ne peut pas être négative.");
        if (instructions?.Length > MaxInstructionsLength)
            throw new ArgumentException("Les instructions ne peuvent pas dépasser 10 000 caractères.");
        var cleanTags = tags.Select(tag => tag?.Trim() ?? "").Where(tag => tag.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (cleanTags.Count > MaxTags) throw new ArgumentException($"Une recette porte au plus {MaxTags} catégories.");
        if (cleanTags.Any(tag => tag.Length > MaxTagLength || tag.Contains(TagSeparator)))
            throw new ArgumentException($"Une catégorie fait au plus {MaxTagLength} caractères et ne contient pas « {TagSeparator} ».");

        Name = name.Trim();
        Servings = servings;
        DurationMinutes = durationMinutes;
        Tags = cleanTags;
        Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions;
        UpdatedAt = now;
    }
}
