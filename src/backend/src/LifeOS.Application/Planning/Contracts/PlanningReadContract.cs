namespace LifeOS.Application.Planning.Contracts;

/// <summary>A sport session of the plan (ADR 0036) as other modules read it, its state computed on read by the planner.</summary>
/// <param name="Title">The routine's or template's name, else the sport really done when a done session took over, else the planned sport.</param>
/// <param name="State">planned, done, notdone or tovalidate (its day passed with nothing).</param>
/// <param name="RemindMinutesBefore">« Me prévenir » : 0 (at the time), 15 or 60; null = no reminder.</param>
public sealed record PlannedSessionReport(Guid Id, DateOnly Date, TimeOnly Start, int DurationMinutes, string Title, string State,
    int? RemindMinutesBefore);

/// <summary>What Claude proposed in the planner and still waits for an answer (ADR 0035, ADR 0036).</summary>
public sealed record PlannedProposalCounts(int Meals, int Sessions);

/// <summary>What the meals of the plan cost between two days (ADR 0047).</summary>
/// <param name="Meals">Meals with a content; « Rien à prévoir » is left out.</param>
/// <param name="Incomplete">Meals with at least one element without a price: the total is below the truth.</param>
public sealed record PlannedMealsCost(DateOnly From, DateOnly To, decimal Computed, decimal Estimated, int Meals, int Incomplete);

/// <summary>Port of the published read contract of the Planning module, implemented next to the planner's state computation.</summary>
public interface IPlanningReadData
{
    /// <summary>The sessions of the plan on these days (proposals not accepted left out), with their state.</summary>
    Task<IReadOnlyList<PlannedSessionReport>> SessionsAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>The meals and sessions proposed by Claude for this day or later, not decided yet.</summary>
    Task<PlannedProposalCounts> ProposalCountsAsync(Guid householdId, DateOnly from, CancellationToken ct);

    /// <summary>What the meals of the plan on these days cost (proposals not accepted left out).</summary>
    Task<PlannedMealsCost> MealsCostAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>Since when the household's Outlook sync fails (ADR 0038); null when it goes through or is not connected.</summary>
    Task<DateTimeOffset?> OutlookFailingSinceAsync(Guid householdId, CancellationToken ct);
}

/// <summary>
/// Published read contract of the Planning module (ADR 0009): what Reminders reads of the planned sport sessions (ADR 0034,
/// ADR 0036), today's sessions for « Me prévenir » and the sessions left « à valider » for « À traiter », the proposals to decide and the Outlook sync
/// failing (ADR 0038).
/// </summary>
public sealed class PlanningReadContract(IPlanningReadData data, TimeProvider clock)
{
    /// <summary>How far back a session left « à valider » is still asked about: the home page reads the same days.</summary>
    public const int ToValidateDays = 28;

    public const string Planned = "planned";
    public const string ToValidate = "tovalidate";

    public DateOnly Today() => PlanningClock.Today(clock);

    /// <summary>Today's sessions of the plan still to do.</summary>
    public async Task<IReadOnlyList<PlannedSessionReport>> SessionsToDoTodayAsync(Guid householdId, CancellationToken ct)
    {
        var today = Today();
        return (await data.SessionsAsync(householdId, today, today, ct)).Where(s => s.State == Planned).ToList();
    }

    /// <summary>Claude's meals and sessions still to accept or refuse; a proposal whose day passed is expired and no longer counts.</summary>
    public Task<PlannedProposalCounts> ProposalCountsAsync(Guid householdId, CancellationToken ct) => data.ProposalCountsAsync(householdId, Today(), ct);

    /// <summary>What the planned meals of this week (Monday to Sunday) and of the next one cost, for Budget; a week without meals is left out.</summary>
    public async Task<IReadOnlyList<PlannedMealsCost>> WeeklyMealsCostAsync(Guid householdId, CancellationToken ct)
    {
        var today = Today();
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var weeks = new List<PlannedMealsCost>();
        foreach (var from in new[] { monday, monday.AddDays(7) })
            if (await data.MealsCostAsync(householdId, from, from.AddDays(6), ct) is { Meals: > 0 } week) weeks.Add(week);
        return weeks;
    }

    /// <summary>Since when the Outlook sync fails (ADR 0038), for « À traiter »; null when it goes through or is not connected.</summary>
    public Task<DateTimeOffset?> OutlookFailingSinceAsync(Guid householdId, CancellationToken ct) => data.OutlookFailingSinceAsync(householdId, ct);

    /// <summary>The sessions of the last <see cref="ToValidateDays"/> days whose day passed with nothing to validate them.</summary>
    public async Task<int> ToValidateCountAsync(Guid householdId, CancellationToken ct)
    {
        var today = Today();
        return (await data.SessionsAsync(householdId, today.AddDays(-ToValidateDays), today.AddDays(-1), ct)).Count(s => s.State == ToValidate);
    }
}
