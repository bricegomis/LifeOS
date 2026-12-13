namespace LifeOS.Domain.Planning;

/// <summary>
/// The three families of ADR 0036 for matching done sessions with planned ones, by the Sport module's sport codes: walking
/// validates nothing (an « en plus »), cycling validates only cycling, every other sport is a big session and validates a big
/// planned session of any sport (the planned run replaced by the HIIT done).
/// </summary>
public static class SportFamilies
{
    public const string Big = "big";
    public const string Cycling = "cycling";
    public const string Walk = "walk";

    public static string Of(string sport) => sport switch
    {
        "walking" => Walk,
        "cycling" => Cycling,
        _ => Big,
    };

    /// <summary>Only big sessions and cycling are planned; a walk is never planned.</summary>
    public static bool IsPlannable(string sport) => Of(sport) != Walk;
}

/// <summary>A planned session that a done session may validate.</summary>
public sealed record PlanSlot(Guid Id, DateOnly Date, TimeOnly Start, string Sport);

/// <summary>A done session (Garmin or typed), by its Paris day and start.</summary>
public sealed record DoneSlot(Guid Id, DateOnly Date, TimeOnly Start, string Sport);

/// <summary>
/// Matching computed on read (ADR 0036): on the same day, one planned session for one done session, of a compatible family;
/// the closest start first, the same sport first on a tie, then the earliest planned session. A done session changed or
/// removed by Garmin simply matches again on the next read.
/// </summary>
public static class SessionMatching
{
    /// <summary>Planned session id → done session id.</summary>
    public static IReadOnlyDictionary<Guid, Guid> Match(IEnumerable<PlanSlot> planned, IEnumerable<DoneSlot> done)
    {
        var plans = planned.ToList();
        var pairs =
            from p in plans
            from d in done
            where p.Date == d.Date && Compatible(p.Sport, d.Sport)
            orderby Math.Abs((p.Start.ToTimeSpan() - d.Start.ToTimeSpan()).TotalMinutes), p.Sport == d.Sport ? 0 : 1, p.Start, d.Start,
                p.Id, d.Id
            select (Plan: p.Id, Done: d.Id);
        var result = new Dictionary<Guid, Guid>();
        var used = new HashSet<Guid>();
        foreach (var (plan, session) in pairs)
        {
            if (result.ContainsKey(plan) || used.Contains(session)) continue;
            result[plan] = session;
            used.Add(session);
        }
        return result;
    }

    /// <summary>Whether a done session of <paramref name="done"/> validates a planned session of <paramref name="planned"/>.</summary>
    public static bool Compatible(string planned, string done)
    {
        var family = SportFamilies.Of(done);
        return family != SportFamilies.Walk && family == SportFamilies.Of(planned);
    }
}

/// <summary>A goal of the week as the Sport module publishes it (ADR 0013, ADR 0036).</summary>
/// <param name="Kind">template, sport, sessions or volume.</param>
/// <param name="Unit">kcal, km or hours for a volume goal.</param>
public sealed record GoalShape(string Kind, Guid? TemplateId, string? Sport, string? Unit, IReadOnlyCollection<string> ExcludedSports);

/// <summary>What a planned session brings to a goal.</summary>
public sealed record PlannedAmount(string Sport, Guid? TemplateId, int DurationMinutes, decimal? DistanceKm);

/// <summary>
/// « Fait / prévu / proposé » of the goals (ADR 0036): what the planned sessions not yet done would add, with the goal's own
/// counting rules. A routine counts in no goal; calories are unknown before the session (no addition).
/// </summary>
public static class PlannedGoals
{
    public static decimal Amount(GoalShape goal, IEnumerable<PlannedAmount> sessions)
    {
        var counted = sessions.Where(s => Counts(goal, s)).ToList();
        return goal.Kind switch
        {
            "template" or "sport" or "sessions" => counted.Count,
            _ => goal.Unit switch
            {
                "km" => counted.Sum(s => s.DistanceKm ?? 0),
                "hours" => Math.Round(counted.Sum(s => s.DurationMinutes) / 60m, 2),
                _ => 0,
            },
        };
    }

    public static bool Counts(GoalShape goal, PlannedAmount session) => goal.Kind switch
    {
        "template" => session.TemplateId == goal.TemplateId,
        "sport" => session.Sport == goal.Sport,
        "sessions" => !goal.ExcludedSports.Contains(session.Sport),
        _ => goal.Sport is null ? !goal.ExcludedSports.Contains(session.Sport) : session.Sport == goal.Sport,
    };
}
