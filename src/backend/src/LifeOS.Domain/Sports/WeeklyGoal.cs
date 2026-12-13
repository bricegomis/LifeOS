using LifeOS.Domain.Common;

namespace LifeOS.Domain.Sports;

/// <summary>
/// What one profile wants to do in a week (ADR 0013), instead of dated expected sessions.
/// Progress is computed on read. A goal is valid from a Monday, until an exclusive Monday once
/// stopped or replaced, so past weeks keep the goal they had. A volume goal may count one sport only and grow by a
/// percentage each week from a starting Monday (ADR 0036): the target of each week is computed on read.
/// </summary>
public sealed class WeeklyGoal : Entity
{
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["template"] = "Par séance type",
        ["sport"] = "Par sport",
        ["sessions"] = "Nombre de séances",
        ["volume"] = "Volume",
    };

    public static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["kcal"] = "Calories (kcal)",
        ["km"] = "Distance (km)",
        ["hours"] = "Durée (heures)",
    };

    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public string Kind { get; private set; } = "";
    public Guid? TemplateId { get; private set; }
    public string? Sport { get; private set; }
    public string? Unit { get; private set; }
    /// <summary>The target; for a growing goal, the target of the week of <see cref="GrowthFrom"/>.</summary>
    public decimal Target { get; private set; }
    /// <summary>Weekly growth of a volume goal, in percent (0 &lt; g ≤ 20); null for a fixed target.</summary>
    public decimal? GrowthPercent { get; private set; }
    /// <summary>Monday whose target is <see cref="Target"/>; set with <see cref="GrowthPercent"/>.</summary>
    public DateOnly? GrowthFrom { get; private set; }
    /// <summary>Sports left out of a global goal (sessions or volume), e.g. walking (ADR 0019).</summary>
    public string[] ExcludedSports { get; private set; } = [];
    public DateOnly ValidFrom { get; private set; }
    public DateOnly? ValidUntil { get; private set; }

    private WeeklyGoal() { }

    public static WeeklyGoal Create(Guid householdId, Guid memberProfileId, WeeklyGoalValues values, DateOnly today)
    {
        if (householdId == Guid.Empty || memberProfileId == Guid.Empty) throw new ArgumentException("Foyer et profil obligatoires.");
        var goal = new WeeklyGoal
        {
            Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId,
            ValidFrom = SportWeek.Monday(today),
        };
        goal.Apply(values, today);
        return goal;
    }

    /// <summary>
    /// Target of the week starting on <paramref name="monday"/>: the fixed target, or for a growing goal
    /// <c>Target × (1 + g)^weeks since GrowthFrom</c> (never below the starting target), rounded to 0.1 km, 0.01 h or 1 kcal.
    /// </summary>
    public decimal TargetFor(DateOnly monday)
    {
        if (GrowthPercent is not { } growth || GrowthFrom is not { } from || monday <= from) return Target;
        var weeks = (monday.DayNumber - from.DayNumber) / 7;
        var value = (double)Target * Math.Pow(1 + (double)growth / 100, weeks);
        var decimals = Unit switch { "km" => 1, "hours" => 2, _ => 0 };
        return Math.Round((decimal)Math.Min(value, 100000), decimals, MidpointRounding.AwayFromZero);
    }

    public bool IsActive => ValidUntil is null;

    public bool AppliesTo(DateOnly monday) => ValidFrom <= monday && (ValidUntil is null || monday < ValidUntil);

    /// <summary>Whether a session counts for this goal's global forms.</summary>
    public bool Counts(SportSession session) => !ExcludedSports.Contains(session.Sport);

    /// <summary>A volume goal of one sport counts only that sport (running, not walking nor cycling).</summary>
    public bool CountsInVolume(SportSession session) => Sport is null ? Counts(session) : session.Sport == Sport;

    /// <summary>
    /// Changes the goal from the current week. A goal created this week is edited in place;
    /// an older one is closed and a new goal is returned, so past weeks keep their goal.
    /// </summary>
    public WeeklyGoal? ChangeFrom(DateOnly today, WeeklyGoalValues values)
    {
        if (!IsActive) throw new ArgumentException("Cet objectif est arrêté.");
        var monday = SportWeek.Monday(today);
        if (ValidFrom >= monday) { Apply(values, today); return null; }
        ValidUntil = monday;
        return Create(HouseholdId, MemberProfileId, values, today);
    }

    /// <summary>
    /// Stops the goal: it still counts for the current week and disappears from the next ones.
    /// Returns false when the goal started this week and can simply be deleted.
    /// </summary>
    public bool Stop(DateOnly today)
    {
        if (!IsActive) return true;
        var monday = SportWeek.Monday(today);
        if (ValidFrom >= monday) return false;
        ValidUntil = monday.AddDays(7);
        return true;
    }

    private void Apply(WeeklyGoalValues values, DateOnly today)
    {
        var kind = values.Kind?.Trim() ?? "";
        if (!Kinds.ContainsKey(kind))
            throw new ArgumentException("Forme d'objectif : template (séance type), sport, sessions (nombre de séances) ou volume.");
        TemplateId = null; Sport = null; Unit = null; ExcludedSports = [];
        switch (kind)
        {
            case "template":
                TemplateId = values.TemplateId ?? throw new ArgumentException("Choisis la séance type de l'objectif.");
                break;
            case "sport":
                Sport = SportCatalog.Require(values.Sport);
                break;
            case "volume":
                var unit = values.Unit?.Trim() ?? "";
                Unit = Units.ContainsKey(unit) ? unit : throw new ArgumentException("Unité : kcal, km ou hours.");
                Sport = string.IsNullOrWhiteSpace(values.Sport) ? null : SportCatalog.Require(values.Sport);
                if (Sport is not null && unit == "km" && !SportCatalog.HasDistance(Sport))
                    throw new ArgumentException("Un volume en km ne vaut que pour un sport à distance.");
                break;
        }
        if (kind == "volume")
        {
            if (values.Target is <= 0 or > 100000) throw new ArgumentException("Cible : plus de 0 et au plus 100000.");
        }
        else if (values.Target is < 1 or > 21 || values.Target != decimal.Truncate(values.Target))
        {
            throw new ArgumentException("Nombre de séances par semaine : entier de 1 à 21.");
        }
        if (values.ExcludedSports is { Count: > 0 } excluded)
        {
            if (kind is not ("sessions" or "volume") || Sport is not null)
                throw new ArgumentException("Seul un objectif global peut exclure des sports.");
            ExcludedSports = excluded.Select(SportCatalog.Require).Distinct().Order().ToArray();
        }
        GrowthPercent = null; GrowthFrom = null;
        if (values.GrowthPercent is { } growth and not 0)
        {
            if (kind != "volume") throw new ArgumentException("Seul un objectif en volume progresse chaque semaine.");
            if (growth is < 0 or > 20) throw new ArgumentException("Progression : plus de 0 et au plus 20 % par semaine.");
            GrowthPercent = Math.Round(growth, 1);
            GrowthFrom = SportWeek.Monday(values.GrowthFrom ?? today);
        }
        Kind = kind;
        Target = values.Target;
    }
}

/// <param name="GrowthPercent">Volume goals only: weekly growth in percent (null or 0 = fixed target).</param>
/// <param name="GrowthFrom">A day of the week whose target is <paramref name="Target"/>; the current week when omitted.</param>
public sealed record WeeklyGoalValues(string Kind, Guid? TemplateId, string? Sport, string? Unit, decimal Target,
    IReadOnlyList<string>? ExcludedSports = null, decimal? GrowthPercent = null, DateOnly? GrowthFrom = null);
