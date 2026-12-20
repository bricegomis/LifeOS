using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>
/// Where a household profile works on a day (ADR 0039): at the office, remote, travelling or off, with an optional note. One per
/// profile and day; no row means nothing is noted. The planner reads it and Claude takes it into account; the app checks nothing
/// against it (a « Vélo taf » on a remote day stays until Claude, or the user, removes it).
/// </summary>
public sealed class Workday : Entity
{
    public const int MaxNoteLength = 200;

    public const string Office = "office";
    public const string Remote = "remote";
    public const string Travel = "travel";
    public const string Off = "off";

    public static readonly IReadOnlyList<string> Statuses = [Office, Remote, Travel, Off];

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public DateOnly Date { get; private set; }
    public string Status { get; private set; } = Office;
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private Workday() { }

    public static Workday Create(Guid householdId, Guid profileId, DateOnly date, string status, string? note, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || profileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var workday = new Workday { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = profileId, Date = date, CreatedAt = now };
        workday.Set(status, note, now);
        return workday;
    }

    /// <summary>Changes the status and the note (an empty note is none).</summary>
    public void Set(string status, string? note, DateTimeOffset now)
    {
        var code = status?.Trim().ToLowerInvariant() ?? "";
        if (!Statuses.Contains(code)) throw new ArgumentException("Statut du jour : office, remote, travel ou off.");
        Status = code;
        Note = PlannedMeal.Clean(note, MaxNoteLength, "Note");
        UpdatedAt = now;
    }
}
