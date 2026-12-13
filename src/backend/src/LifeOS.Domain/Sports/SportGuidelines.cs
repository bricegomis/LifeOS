using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// « Consignes pour Claude » of one profile (ADR 0036): what is not counted (rest, sessions that do not go together, habits),
/// free text written in the app or by Claude, read before proposing sessions, never checked by the app. The goals hold the figures.
/// </summary>
public sealed class SportGuidelines : Entity
{
    public const int MaxTextLength = 4000;
    public const string ByUser = "user";
    public const string ByAssistant = "assistant";

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Text { get; private set; } = "";
    /// <summary>user or assistant: who wrote the current text.</summary>
    public string UpdatedBy { get; private set; } = ByUser;
    public DateTimeOffset UpdatedAt { get; private set; }

    private SportGuidelines() { }

    public static SportGuidelines Create(Guid householdId, Guid memberProfileId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        return new SportGuidelines { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId, UpdatedAt = now };
    }

    public void Write(string? text, string by, DateTimeOffset now)
    {
        var value = text?.Trim() ?? "";
        if (value.Length > MaxTextLength) throw new ArgumentException($"Les consignes font au plus {MaxTextLength} caractères.");
        if (by is not (ByUser or ByAssistant)) throw new ArgumentException("Auteur : user ou assistant.");
        Text = value;
        UpdatedBy = by;
        UpdatedAt = now;
    }
}
