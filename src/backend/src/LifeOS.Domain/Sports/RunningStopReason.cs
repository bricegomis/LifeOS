using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// Why a profile stopped running (ADR 0043): a code from a fixed list, no text. The stop itself is computed on read; it is
/// known by the day of its last run, so the reason stays when the length of a stop changes.
/// </summary>
public sealed class RunningStopReason : Entity
{
    public static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["injury"] = "Blessure",
        ["illness"] = "Maladie",
        ["holiday"] = "Vacances",
        ["other"] = "Autre",
    };

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public DateOnly LastRunOn { get; private set; }
    public string Reason { get; private set; } = "";

    private RunningStopReason() { }

    public static RunningStopReason Create(Guid householdId, Guid memberProfileId, DateOnly lastRunOn, string reason)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var row = new RunningStopReason { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId, LastRunOn = lastRunOn };
        row.Set(reason);
        return row;
    }

    public void Set(string reason)
    {
        if (!Reasons.ContainsKey(reason)) throw new ArgumentException("Raison d'un arrêt : injury, illness, holiday ou other.");
        Reason = reason;
    }
}
