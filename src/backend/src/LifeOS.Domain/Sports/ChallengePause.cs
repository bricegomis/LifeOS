using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>Days when a profile's daily challenges are not counted, e.g. with a sore back (ADR 0043).</summary>
public sealed class ChallengePause : Entity
{
    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public DateOnly From { get; private set; }
    /// <summary>Last paused day; null while the pause runs.</summary>
    public DateOnly? Until { get; private set; }

    private ChallengePause() { }

    public static ChallengePause Start(Guid householdId, Guid memberProfileId, DateOnly today)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        return new ChallengePause { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId, From = today };
    }

    public bool Covers(DateOnly day) => day >= From && (Until is null || day <= Until);

    /// <summary>Counting starts again today. False when no whole day was paused: the pause is to be removed.</summary>
    public bool End(DateOnly today)
    {
        if (today <= From) return false;
        Until ??= today.AddDays(-1);
        return true;
    }
}
