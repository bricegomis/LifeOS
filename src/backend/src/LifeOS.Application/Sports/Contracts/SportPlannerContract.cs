using LifeOS.Domain.Sports;

namespace LifeOS.Application.Sports.Contracts;

/// <summary>
/// The sport tables the planner contract needs besides <see cref="ISportReadData"/>; implemented by Infrastructure on the
/// shared unit of work. <see cref="Add"/> only stages: the planner saves once, with its own change.
/// </summary>
public interface ISportPlannerData
{
    Task<SportTemplate?> TemplateAsync(Guid householdId, Guid id, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, string>> RoutineNamesAsync(Guid householdId, Guid profileId, CancellationToken ct);
    void Add(SportSession session);
}

/// <summary>A sport of the fixed list (ADR 0013).</summary>
public sealed record PlannerSportDto(string Code, string Label, bool HasDistance);

/// <summary>A session template as the planner copies it (ADR 0036): its values are copied, never followed.</summary>
public sealed record PlannerTemplateDto(Guid Id, string Name, string Sport, int DurationMinutes, decimal? DistanceKm);

/// <summary>A day where a routine of the profile has a finished pass: the planned session of that routine is done.</summary>
public sealed record RoutinePassDayDto(Guid RoutineId, DateOnly Date);

/// <summary>« Faite » by hand: a done session with the planned values, which the user may correct in Sport.</summary>
public sealed record PlannerDoneValues(DateOnly Date, TimeOnly Start, int DurationMinutes, string Sport, Guid? TemplateId,
    decimal? DistanceKm, string? Notes);

/// <summary>
/// Published contract of the Sport module for the planner (ADR 0009, ADR 0036): the sports, the templates and routines a
/// planned session points to, the done sessions and the finished routine passes that validate planned sessions, and the
/// only write of the planner into Sport, the session created by « Faite ». Sport knows nothing of the planner.
/// </summary>
public sealed class SportPlannerContract(ISportReadData read, ISportPlannerData data, TimeProvider clock)
{
    /// <summary>The sport routines are done in when the planned session does not say: « Renforcement ».</summary>
    public const string RoutineSport = "bodyweight";

    public static IReadOnlyList<PlannerSportDto> Sports() =>
        SportCatalog.Sports.Select(s => new PlannerSportDto(s.Key, s.Value, SportCatalog.HasDistance(s.Key))).ToList();

    /// <summary>The sport of this code, or an error listing the codes.</summary>
    public static PlannerSportDto Sport(string? code)
    {
        var sport = SportCatalog.Require(code);
        return new PlannerSportDto(sport, SportCatalog.Sports[sport], SportCatalog.HasDistance(sport));
    }

    public static string Label(string code) => SportCatalog.Sports.GetValueOrDefault(code, code);

    /// <summary>A planned distance only for a sport with a distance.</summary>
    public static decimal? CheckDistance(string sport, decimal? distanceKm) => SportCatalog.CheckDistance(sport, distanceKm);

    /// <summary>A template of the household, not archived (an archived one stays on a session that already had it).</summary>
    public async Task<PlannerTemplateDto> TemplateAsync(Guid householdId, Guid id, bool allowArchived, CancellationToken ct)
    {
        var template = await data.TemplateAsync(householdId, id, ct) ?? throw new ArgumentException("Séance type introuvable dans ton foyer.");
        if (template.IsArchived && !allowArchived) throw new ArgumentException("Cette séance type est archivée.");
        return new PlannerTemplateDto(template.Id, template.Name, template.Sport, template.DurationMinutes, template.DistanceKm);
    }

    /// <summary>The names of the profile's routines.</summary>
    public Task<IReadOnlyDictionary<Guid, string>> RoutineNamesAsync(Guid householdId, Guid profileId, CancellationToken ct) =>
        data.RoutineNamesAsync(householdId, profileId, ct);

    /// <summary>The profile's done sessions of these days, Garmin or typed, with their follow-up.</summary>
    public async Task<IReadOnlyList<SportSessionDto>> SessionsAsync(Guid householdId, Guid profileId, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        var sessions = await read.SessionsAsync(householdId, profileId, from, to, ct);
        if (sessions.Count == 0) return [];
        var names = await read.TemplateNamesAsync(householdId, ct);
        return sessions.OrderBy(s => s.StartedAt).ThenBy(s => s.CreatedAt).Select(s => SportSessionDto.From(s, names)).ToList();
    }

    /// <summary>The days of these routines of the profile with a finished pass (ADR 0015), from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public async Task<IReadOnlyList<RoutinePassDayDto>> FinishedPassesAsync(Guid householdId, Guid profileId, IReadOnlyCollection<Guid> routineIds,
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (routineIds.Count == 0) return [];
        var routines = (await read.RoutinesAsync(householdId, profileId, ct)).Where(r => routineIds.Contains(r.Id)).ToDictionary(r => r.Id);
        if (routines.Count == 0) return [];
        var passes = (await read.RoutineSessionsAsync(householdId, routines.Keys.ToList(), ct)).Where(p => p.Date >= from && p.Date <= to).ToList();
        if (passes.Count == 0) return [];
        var ticks = await read.CompletionsAsync(householdId, routines.Keys.ToList(), ct);
        return passes.Where(p => p.IsFinished(routines[p.RoutineId], ticks))
            .Select(p => new RoutinePassDayDto(p.RoutineId, p.Date)).Distinct().ToList();
    }

    /// <summary>Stages a typed done session with the planned values (ADR 0036, « Faite »); the caller saves. Returns its id.</summary>
    public async Task<Guid> LogDoneAsync(Guid householdId, Guid profileId, PlannerDoneValues values, CancellationToken ct)
    {
        int? calories = null;
        if (values.TemplateId is { } templateId)
            calories = (await data.TemplateAsync(householdId, templateId, ct) ?? throw new ArgumentException("Séance type introuvable dans ton foyer.")).Calories;
        var startedAt = SportClock.At(values.Date, values.Start);
        var session = SportSession.Create(householdId, profileId, new SportSessionValues(values.Date, startedAt,
            startedAt.AddMinutes(values.DurationMinutes), values.Sport, values.TemplateId, values.DurationMinutes,
            SportCatalog.HasDistance(values.Sport) ? values.DistanceKm : null, calories, null, null, null, null, values.Notes ?? ""),
            SportClock.Today(clock), clock.GetUtcNow());
        data.Add(session);
        return session.Id;
    }
}
