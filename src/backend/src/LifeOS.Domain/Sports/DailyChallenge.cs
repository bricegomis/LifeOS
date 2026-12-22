using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// A daily habit with a number (ADR 0013): "100 pompes", "20 min de mobilité". Filled by
/// cumulated entries during the day; no calories, not a session. Its target and jokers change
/// from a given day, so past days are judged with the rule they had.
/// </summary>
public sealed class DailyChallenge : Entity
{
    public static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["reps"] = "Répétitions",
        ["minutes"] = "Minutes",
    };

    public const int MaxJokersPerWeek = 2;
    public const int MaxWeeklyLevels = 12;

    private readonly List<ChallengeRule> _rules = [];
    private readonly List<ChallengeWeeklyTarget> _weeklyTargets = [];

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Name { get; private set; } = "";
    public string Unit { get; private set; } = "";
    public DateOnly StartedOn { get; private set; }
    /// <summary>Last day counted; null while the challenge runs.</summary>
    public DateOnly? StoppedOn { get; private set; }
    public IReadOnlyList<ChallengeRule> Rules => _rules;
    /// <summary>Weekly totals to climb one by one, smallest first (ADR 0045); empty when the challenge has no levels.</summary>
    public List<int> WeeklyLevels { get; private set; } = [];
    /// <summary>The level asked from each Monday on.</summary>
    public IReadOnlyList<ChallengeWeeklyTarget> WeeklyTargets => _weeklyTargets;
    /// <summary>Monday of the last won week after which the user chose to stay at this level: no proposal until another one.</summary>
    public DateOnly? LevelKeptOn { get; private set; }

    private DailyChallenge() { }

    public static DailyChallenge Create(Guid householdId, Guid memberProfileId, string name, string unit,
        int dailyTarget, int jokersPerWeek, DateOnly today)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var code = unit?.Trim() ?? "";
        if (!Units.ContainsKey(code)) throw new ArgumentException("Unité : reps (répétitions) ou minutes.");
        var challenge = new DailyChallenge
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId,
            Unit = code, StartedOn = today,
        };
        challenge.Rename(name);
        challenge._rules.Add(ChallengeRule.Create(today, dailyTarget, jokersPerWeek));
        return challenge;
    }

    public bool IsActive => StoppedOn is null;

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            throw new ArgumentException("Nom du défi obligatoire (100 caractères maximum).");
        Name = name.Trim();
    }

    /// <summary>The rule in force on a day (the first one before the start).</summary>
    public ChallengeRule RuleOn(DateOnly day) =>
        _rules.Where(rule => rule.ValidFrom <= day).MaxBy(rule => rule.ValidFrom) ?? _rules.MinBy(rule => rule.ValidFrom)!;

    /// <summary>A new target or joker count applies from today; past days keep theirs.</summary>
    public void ChangeRule(int dailyTarget, int jokersPerWeek, DateOnly today)
    {
        if (!IsActive) throw new ArgumentException("Ce défi est arrêté.");
        var current = RuleOn(today);
        if (current.DailyTarget == dailyTarget && current.JokersPerWeek == jokersPerWeek) return;
        var changed = ChallengeRule.Create(today, dailyTarget, jokersPerWeek);
        // The user's own change also replaces the target a level accepted for next Monday would bring.
        _rules.RemoveAll(rule => rule.ValidFrom > today);
        SetRule(changed);
    }

    // A rule already starting that day is edited in place (same key), otherwise a new one is added.
    private void SetRule(ChallengeRule changed)
    {
        if (_rules.SingleOrDefault(rule => rule.ValidFrom == changed.ValidFrom) is { } existing) existing.CopyFrom(changed);
        else _rules.Add(changed);
    }

    /// <summary>The weekly total asked in the week of a day; null when the challenge had no level then.</summary>
    public int? WeeklyTargetOn(DateOnly day) => _weeklyTargets.Where(t => t.ValidFrom <= day).MaxBy(t => t.ValidFrom)?.Target;

    /// <summary>The last level chosen, which may only start next Monday.</summary>
    public ChallengeWeeklyTarget? LatestWeeklyTarget => _weeklyTargets.MaxBy(t => t.ValidFrom);

    /// <summary>
    /// Replaces the levels; an empty list removes them with their history. The current level stays when it is still in the list,
    /// otherwise the nearest one below it (or the first) applies from this week; the daily target follows only then.
    /// </summary>
    public void SetWeeklyLevels(IReadOnlyCollection<int> levels, DateOnly today)
    {
        if (!IsActive) throw new ArgumentException("Ce défi est arrêté.");
        if (levels.Count > MaxWeeklyLevels) throw new ArgumentException($"{MaxWeeklyLevels} niveaux au maximum.");
        if (levels.Any(level => level is < 1 or > 100000)) throw new ArgumentException("Niveau : un total de 1 à 100000 par semaine.");
        var sorted = levels.Distinct().Order().ToList();
        if (sorted.SequenceEqual(WeeklyLevels)) return;
        var current = LatestWeeklyTarget?.Target;
        WeeklyLevels = sorted;
        if (sorted.Count == 0) { _weeklyTargets.Clear(); LevelKeptOn = null; return; }
        if (current is { } target && sorted.Contains(target)) return;
        StartLevel(sorted.LastOrDefault(level => level <= current, sorted[0]), today, today);
    }

    /// <summary>
    /// Goes to another level of the list, up or down. It applies from this week, except a higher one once this week's total is
    /// already reached: it then starts next Monday. The daily target follows, a seventh of the week rounded up.
    /// </summary>
    public void ChangeWeeklyLevel(int target, int weekTotal, DateOnly today)
    {
        if (!IsActive) throw new ArgumentException("Ce défi est arrêté.");
        if (!WeeklyLevels.Contains(target)) throw new ArgumentException("Ce niveau n'est pas dans la liste du défi.");
        var current = WeeklyTargetOn(today);
        if (target == LatestWeeklyTarget?.Target) return;
        var next = target > current && weekTotal >= current;
        StartLevel(target, next ? SportWeek.Monday(today).AddDays(7) : today, today);
    }

    /// <summary>Stays at the current level: the next one is proposed again only after another won week.</summary>
    public void KeepWeeklyLevel(IReadOnlyDictionary<DateOnly, int> dayTotals, DateOnly today)
    {
        if (ChallengeWeek.Compute(this, dayTotals, today)?.LastWonAtLevel is { } week) LevelKeptOn = week;
    }

    private void StartLevel(int target, DateOnly from, DateOnly today)
    {
        var monday = SportWeek.Monday(from);
        _weeklyTargets.RemoveAll(t => t.ValidFrom > monday);
        if (_weeklyTargets.SingleOrDefault(t => t.ValidFrom == monday) is { } existing) existing.ChangeTo(target);
        else _weeklyTargets.Add(ChallengeWeeklyTarget.Create(monday, target));
        LevelKeptOn = null;
        _rules.RemoveAll(rule => rule.ValidFrom > today);
        SetRule(ChallengeRule.Create(from, DailyShare(target), RuleOn(today).JokersPerWeek));
    }

    public static int DailyShare(int weeklyTarget) => (weeklyTarget + 6) / 7;

    /// <summary>Stops counting after today; the history stays.</summary>
    public void Stop(DateOnly today)
    {
        if (IsActive) StoppedOn = today < StartedOn ? StartedOn : today;
    }

    public ChallengeEntry Log(DateOnly day, int quantity, DateOnly today, DateTimeOffset now)
    {
        if (!IsActive) throw new ArgumentException("Ce défi est arrêté.");
        if (day > today) throw new ArgumentException("Impossible d'ajouter une série dans le futur.");
        if (day < StartedOn) throw new ArgumentException("Ce jour est avant le début du défi.");
        return ChallengeEntry.Create(HouseholdId, Id, day, quantity, now);
    }
}

/// <summary>Target and jokers of a challenge from a day on.</summary>
public sealed class ChallengeRule
{
    public DateOnly ValidFrom { get; private set; }
    public int DailyTarget { get; private set; }
    public int JokersPerWeek { get; private set; }

    private ChallengeRule() { }

    public static ChallengeRule Create(DateOnly validFrom, int dailyTarget, int jokersPerWeek)
    {
        if (dailyTarget is < 1 or > 100000) throw new ArgumentException("Cible par jour : 1 à 100000.");
        if (jokersPerWeek is < 0 or > DailyChallenge.MaxJokersPerWeek) throw new ArgumentException("Jokers par semaine : 0 à 2.");
        return new ChallengeRule { ValidFrom = validFrom, DailyTarget = dailyTarget, JokersPerWeek = jokersPerWeek };
    }

    internal void CopyFrom(ChallengeRule other)
    {
        DailyTarget = other.DailyTarget;
        JokersPerWeek = other.JokersPerWeek;
    }
}

/// <summary>Weekly total asked from a Monday on (ADR 0045).</summary>
public sealed class ChallengeWeeklyTarget
{
    public DateOnly ValidFrom { get; private set; }
    public int Target { get; private set; }

    private ChallengeWeeklyTarget() { }

    internal static ChallengeWeeklyTarget Create(DateOnly monday, int target) => new() { ValidFrom = monday, Target = target };
    internal void ChangeTo(int target) => Target = target;
}

/// <summary>One set added to a challenge ("+20"). The day's total is the sum of its entries.</summary>
public sealed class ChallengeEntry : Entity
{
    public Guid HouseholdId { get; private set; }
    public Guid ChallengeId { get; private set; }
    public DateOnly Date { get; private set; }
    public int Quantity { get; private set; }
    public DateTimeOffset LoggedAt { get; private set; }

    private ChallengeEntry() { }

    internal static ChallengeEntry Create(Guid householdId, Guid challengeId, DateOnly date, int quantity, DateTimeOffset now)
    {
        if (quantity is < 1 or > 10000) throw new ArgumentException("Quantité : 1 à 10000.");
        return new ChallengeEntry { Id = Guid.NewGuid(), HouseholdId = householdId, ChallengeId = challengeId, Date = date, Quantity = quantity, LoggedAt = now };
    }
}
