using LifeOS.Domain.Common;

namespace LifeOS.Domain.Food.Needs;

/// <summary>
/// A piece of the household's kitchen equipment (ADR 0030), had or not had: « pas de micro-ondes » matters as much as
/// « un congélateur » when the assistant writes a recipe.
/// </summary>
public sealed class KitchenEquipment : Entity
{
    public const int MaxNameLength = 100;
    public const int MaxDetailLength = 300;

    public Guid HouseholdId { get; private set; }
    public string Name { get; private set; } = "";
    public bool Has { get; private set; }
    public string? Detail { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private KitchenEquipment() { }

    public static KitchenEquipment Create(Guid householdId, string name, bool has, string? detail, DateTimeOffset? now = null)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Le matériel appartient à un foyer.");
        var timestamp = now ?? DateTimeOffset.UtcNow;
        var equipment = new KitchenEquipment { Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = timestamp };
        equipment.Update(name, has, detail, timestamp);
        return equipment;
    }

    public void Update(string name, bool has, string? detail, DateTimeOffset? now = null)
    {
        Name = NeedRule.Required(name, MaxNameLength, "Le nom");
        Has = has;
        Detail = NeedRule.Optional(detail, MaxDetailLength, "La précision");
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }
}

/// <summary>
/// A free text of the food needs page (ADR 0030): the notes of one profile (tastes, foods not liked), or the household's
/// cooking habits when <see cref="MemberProfileId"/> is null.
/// </summary>
public sealed class FoodNeedsNote : Entity
{
    public const int MaxTextLength = 4000;

    public Guid HouseholdId { get; private set; }
    /// <summary>The profile the notes are about; null for the household's cooking habits.</summary>
    public Guid? MemberProfileId { get; private set; }
    public string Text { get; private set; } = "";
    public DateTimeOffset UpdatedAt { get; private set; }

    private FoodNeedsNote() { }

    public static FoodNeedsNote Create(Guid householdId, Guid? memberProfileId, string text, DateTimeOffset? now = null)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Une note appartient à un foyer.");
        var note = new FoodNeedsNote { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId };
        note.Update(text, now);
        return note;
    }

    public void Update(string text, DateTimeOffset? now = null)
    {
        Text = NeedRule.Required(text, MaxTextLength, "Le texte");
        UpdatedAt = now ?? DateTimeOffset.UtcNow;
    }
}
