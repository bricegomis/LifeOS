using System.ComponentModel.DataAnnotations;
using LifeOS.Application.Common;
using LifeOS.Application.Planning;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Planning;

/// <summary>
/// A sport session of the planner as the app or Claude sends it (ADR 0036): a day, a start (15-min steps, 6:00-21:00), an
/// approximate duration, and a sport, or a template or a routine whose values are copied. Without <paramref name="Sport"/>, the
/// template's sport, or « Renforcement » for a routine; without <paramref name="DurationMinutes"/>, the template's duration
/// (rounded up to 15 minutes), else 60 minutes.
/// </summary>
/// <param name="RemindMinutesBefore">« Me prévenir » : 0 (à l'heure), 15 or 60; null = no reminder.</param>
public sealed record PlannedSessionRequest(
    DateOnly Date,
    TimeOnly Start,
    [property: Range(15, 900)] int? DurationMinutes = null,
    string? Sport = null,
    Guid? TemplateId = null,
    Guid? RoutineId = null,
    [property: Range(0, 1000)] decimal? DistanceKm = null,
    [property: StringLength(PlannedSession.MaxNoteLength)] string? Note = null,
    int? RemindMinutesBefore = null);

public sealed record SessionMoveRequest(DateOnly Date, TimeOnly Start, [property: Range(15, 900)] int DurationMinutes);

public sealed record SessionRefuseRequest([property: StringLength(PlannedSession.MaxReasonLength)] string? Reason = null);

/// <summary>« Faite » : the done session takes the planned values, or these corrections.</summary>
public sealed record SessionDoneRequest(TimeOnly? Start = null, [property: Range(1, 900)] int? DurationMinutes = null, string? Sport = null,
    [property: Range(0, 1000)] decimal? DistanceKm = null);

public sealed record SessionNotDoneRequest([property: StringLength(PlannedSession.MaxReasonLength)] string? Reason = null);

/// <summary>The done session that validated a planned session.</summary>
/// <param name="Source">garmin or manual.</param>
public sealed record PlannedSessionDoneDto(Guid Id, string Sport, string SportLabel, DateTimeOffset StartedAt, DateTimeOffset EndedAt,
    int DurationMinutes, decimal? DistanceKm, string Source);

/// <param name="State">planned, done, notdone, tovalidate (its day passed with nothing), pending (proposed), refused or expired.</param>
/// <param name="DoneBy">For a done session: garmin or session (a matching done session), routine (a finished pass) or hand (« Faite »).</param>
/// <param name="DoneSession">The done session shown in place of the planned one, when there is one.</param>
/// <param name="MealOverlaps">Meals of the plan whose time overlaps this session: a warning, nothing is moved.</param>
/// <param name="Workday">The status of the session's day for its profile (ADR 0039): office, remote, travel, off, or null.</param>
public sealed record PlannedSessionDto(Guid Id, DateOnly Date, TimeOnly Start, TimeOnly End, int DurationMinutes, string Sport,
    string SportLabel, Guid? TemplateId, string? TemplateName, Guid? RoutineId, string? RoutineName, decimal? DistanceKm, string? Note,
    int? RemindMinutesBefore, string State, string? DoneBy, PlannedSessionDoneDto? DoneSession, string? NotDoneReason, Guid? ProposalId,
    string? RefuseReason, IReadOnlyList<Guid> MealOverlaps, string? Workday);

/// <summary>A goal of the week: done (sessions really done), planned (sessions of the plan still to do) and proposed (waiting).</summary>
public sealed record PlannerGoalDto(Guid GoalId, string Label, string Kind, string? Unit, decimal Target, decimal Achieved, decimal Planned,
    decimal Proposed, bool Reached, bool Partial);

/// <summary>A day still bothered after a session (« Suites de la séance »), shown in pink in the planner.</summary>
public sealed record DiscomfortDayDto(DateOnly Date, Guid SessionId, string SportLabel, IReadOnlyList<string> ZoneLabels, int MaxIntensity,
    bool PreventedTraining, string? Note);

/// <param name="ExtraSessions">Done sessions of the week that validate no planned session (a walk, a run not planned).</param>
public sealed record PlannerSportWeekDto(DateOnly Monday, DateOnly Sunday, IReadOnlyList<PlannerGoalDto> Goals,
    IReadOnlyList<SportSessionDto> ExtraSessions, IReadOnlyList<DiscomfortDayDto> Discomfort);

/// <summary>
/// Management code of the planned sport sessions (ADR 0036), shared by the endpoints, the assistant tools and the proposals of
/// <see cref="MealPlanLibrary"/>. Sport is read and written only through <see cref="SportPlannerContract"/> and
/// <see cref="SportReadContract"/>; whether a session is done is computed on read, never stored, unless decided by hand.
/// </summary>
public sealed class SessionPlanLibrary(LifeOSDbContext db, SportPlannerContract sport, SportReadContract sportReports, TimeProvider clock)
{
    public const int DefaultDuration = 60;

    private DateOnly Today => PlanningClock.Today(clock);

    /// <summary>The sessions of these days: the plan and the proposed ones still waiting; refused and expired ones too with <paramref name="decided"/>.</summary>
    public async Task<List<PlannedSessionDto>> ListAsync(Guid householdId, DateOnly from, DateOnly to, bool decided, CancellationToken ct)
    {
        if (to < from) throw new ArgumentException("La fin de la période est avant son début.");
        if (to.DayNumber - from.DayNumber >= MealPlanLibrary.MaxRangeDays) throw new ArgumentException($"Au plus {MealPlanLibrary.MaxRangeDays} jours à la fois.");
        var today = Today;
        var sessions = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.Date >= from && s.Date <= to).ToListAsync(ct);
        var shown = sessions.Where(s => decided || s.IsInPlan || s.IsPendingOn(today))
            .OrderBy(s => s.Date).ThenBy(s => s.Start).ThenBy(s => s.CreatedAt).ToList();
        return await ToDtosAsync(householdId, shown, ct);
    }

    public async Task<PlannedSessionDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.PlannedSessions.AsNoTracking().SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        return session is null ? null : (await ToDtosAsync(householdId, [session], ct))[0];
    }

    /// <summary>A session the user plans, for the household's main profile.</summary>
    public async Task<PlannedSessionDto> CreateAsync(Guid householdId, PlannedSessionRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var profile = await MainProfileAsync(householdId, ct);
        var (values, duration) = await ValuesAsync(householdId, profile, null, request, ct);
        var session = PlannedSession.Plan(householdId, profile, request.Date, request.Start, duration, now);
        session.Describe(values, now);
        db.PlannedSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return (await GetAsync(householdId, session.Id, ct))!;
    }

    /// <summary>Replaces a session of the plan, or a proposed session still waiting.</summary>
    public async Task<PlannedSessionDto?> UpdateAsync(Guid householdId, Guid id, PlannedSessionRequest request, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        var today = Today;
        session.CheckEditable(today);
        if (session.Decision == PlannedMeal.Pending && request.Date < today) throw new ArgumentException("Une séance proposée n'est pas dans le passé.");
        var now = clock.GetUtcNow();
        var (values, duration) = await ValuesAsync(householdId, session.MemberProfileId, session, request, ct);
        session.Move(request.Date, request.Start, duration, now);
        session.Describe(values, now);
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Drag and drop: a new day, start or duration. Several sessions may share a time: nothing is swapped.</summary>
    public async Task<PlannedSessionDto?> MoveAsync(Guid householdId, Guid id, SessionMoveRequest request, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        var today = Today;
        session.CheckEditable(today);
        if (session.Decision == PlannedMeal.Pending && request.Date < today) throw new ArgumentException("Une séance proposée n'est pas dans le passé.");
        session.Move(request.Date, request.Start, request.DurationMinutes, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Removes a session of the plan (a done session created by « Faite » stays in Sport); a proposed one is refused, not deleted.</summary>
    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return false;
        if (!session.IsInPlan) throw new ArgumentException("Une séance proposée se refuse, elle ne se supprime pas.");
        db.PlannedSessions.Remove(session);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PlannedSessionDto?> AcceptAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        session.Accept(Today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    public async Task<PlannedSessionDto?> RefuseAsync(Guid householdId, Guid id, string? reason, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        session.Refuse(reason, Today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>
    /// « Faite » by hand: a done session is created in Sport with the planned values (or the corrections given) unless a
    /// done session already validates it; a routine session creates nothing (its passes are its history).
    /// </summary>
    public async Task<PlannedSessionDto?> MarkDoneAsync(Guid householdId, Guid id, SessionDoneRequest request, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        var today = Today;
        if (session.Outcome == PlannedSession.Done) throw new ArgumentException("Cette séance est déjà marquée faite.");
        var current = await GetAsync(householdId, id, ct);
        Guid? created = null;
        if (session.RoutineId is null && current?.DoneSession is null && session.Date <= today)
        {
            var code = request.Sport is null ? session.Sport : PlannedSportCode(request.Sport);
            created = await sport.LogDoneAsync(householdId, session.MemberProfileId, new PlannerDoneValues(session.Date,
                request.Start ?? session.Start, request.DurationMinutes ?? session.DurationMinutes, code,
                code == session.Sport ? session.TemplateId : null,
                SportPlannerContract.CheckDistance(code, request.DistanceKm ?? (code == session.Sport ? session.DistanceKm : null)),
                session.Note), ct);
        }
        session.MarkDone(created ?? current?.DoneSession?.Id, today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>« Pas faite », with an optional reason Claude reads.</summary>
    public async Task<PlannedSessionDto?> MarkNotDoneAsync(Guid householdId, Guid id, string? reason, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        session.MarkNotDone(reason, Today, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>Forgets « Faite » or « Pas faite »: Garmin and the routine decide again. A done session created by « Faite » stays.</summary>
    public async Task<PlannedSessionDto?> ClearOutcomeAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var session = await db.PlannedSessions.SingleOrDefaultAsync(s => s.HouseholdId == householdId && s.Id == id, ct);
        if (session is null) return null;
        session.ClearOutcome(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(householdId, id, ct);
    }

    /// <summary>
    /// The sport side of a week of the planner (ADR 0036): each goal done / planned / proposed, the done sessions that validate
    /// no planned session, and the days still bothered after a session.
    /// </summary>
    public async Task<PlannerSportWeekDto> WeekAsync(Guid householdId, DateOnly day, CancellationToken ct)
    {
        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);
        var profile = await MainProfileAsync(householdId, ct);
        var report = (await sportReports.WeeksAsync(householdId, profile, monday, 1, ct))[0];
        var planned = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == profile && s.Date >= monday && s.Date <= sunday).ToListAsync(ct);
        var dtos = await ToDtosAsync(householdId, planned, ct);
        var states = dtos.ToDictionary(d => d.Id, d => d.State);
        PlannedAmount Amount(PlannedSession s) => new(s.Sport, s.TemplateId, s.DurationMinutes, s.DistanceKm);
        var toDo = planned.Where(s => s.RoutineId is null && states[s.Id] == "planned").Select(Amount).ToList();
        var proposed = planned.Where(s => s.RoutineId is null && states[s.Id] == PlannedMeal.Pending).Select(Amount).ToList();
        var goals = report.Goals.Select(g =>
        {
            var shape = new GoalShape(g.Goal.Kind, g.Goal.TemplateId, g.Goal.Sport, g.Goal.Unit, g.Goal.ExcludedSports);
            return new PlannerGoalDto(g.Goal.Id, g.Goal.Label, g.Goal.Kind, g.Goal.Unit, g.Target, g.Achieved,
                PlannedGoals.Amount(shape, toDo), PlannedGoals.Amount(shape, proposed), g.Reached, g.Partial);
        }).ToList();
        var used = dtos.Where(d => d.DoneSession is not null).Select(d => d.DoneSession!.Id).ToHashSet();
        var sessions = await sport.SessionsAsync(householdId, profile, monday.AddDays(-14), sunday, ct);
        var extra = sessions.Where(s => s.Date >= monday && !used.Contains(s.Id)).ToList();
        var discomfort = sessions.Where(s => s.Aftermath is not null)
            .SelectMany(s => Enumerable.Range(1, s.Aftermath!.Days).Select(n => s.Date.AddDays(n))
                .Where(d => d >= monday && d <= sunday)
                .Select(d => new DiscomfortDayDto(d, s.Id, s.SportLabel, s.Aftermath.ZoneLabels, s.Aftermath.MaxIntensity,
                    s.Aftermath.PreventedTraining, s.Aftermath.Note)))
            .OrderBy(d => d.Date).ToList();
        return new PlannerSportWeekDto(monday, sunday, goals, extra, discomfort);
    }

    // Proposals (called by MealPlanLibrary, which saves)

    /// <summary>Stages the sessions of a proposal; the waiting sessions of older proposals on the same days expire.</summary>
    internal async Task<List<PlannedSession>> StageProposalAsync(Guid householdId, Guid proposalId, IReadOnlyList<PlannedSessionRequest> items,
        CancellationToken ct)
    {
        if (items.Count == 0) return [];
        var now = clock.GetUtcNow();
        var today = Today;
        var profile = await MainProfileAsync(householdId, ct);
        var sessions = new List<PlannedSession>();
        foreach (var item in items)
        {
            var (values, duration) = await ValuesAsync(householdId, profile, null, item, ct);
            var session = PlannedSession.Propose(householdId, profile, proposalId, item.Date, item.Start, duration, today, now);
            session.Describe(values, now);
            sessions.Add(session);
        }
        var dates = sessions.Select(s => s.Date).ToHashSet();
        var older = await db.PlannedSessions.Where(s => s.HouseholdId == householdId && s.Decision == PlannedMeal.Pending && dates.Contains(s.Date))
            .ToListAsync(ct);
        foreach (var old in older) old.Expire(now);
        db.PlannedSessions.AddRange(sessions);
        return sessions;
    }

    /// <summary>The DTOs, their state computed with every planned and done session of their days.</summary>
    internal async Task<List<PlannedSessionDto>> ToDtosAsync(Guid householdId, IReadOnlyList<PlannedSession> sessions, CancellationToken ct)
    {
        if (sessions.Count == 0) return [];
        var today = Today;
        var dates = sessions.Select(s => s.Date).ToHashSet();
        var (from, to) = (dates.Min(), dates.Max());
        var sameDays = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.Date >= from && s.Date <= to).ToListAsync(ct);
        var inPlan = sameDays.Where(s => s.IsInPlan && dates.Contains(s.Date)).ToList();
        var done = new Dictionary<Guid, SportSessionDto>();
        var matched = new Dictionary<Guid, Guid>();
        var routineDays = new HashSet<(Guid, DateOnly)>();
        foreach (var profile in sessions.Select(s => s.MemberProfileId).Distinct())
        {
            var own = inPlan.Where(s => s.MemberProfileId == profile).ToList();
            var read = (await sport.SessionsAsync(householdId, profile, from, to, ct)).Where(s => dates.Contains(s.Date)).ToList();
            foreach (var s in read) done[s.Id] = s;
            var claimed = own.Where(s => s.DoneSessionId is not null).Select(s => s.DoneSessionId!.Value).ToHashSet();
            var pairs = SessionMatching.Match(
                own.Where(s => s.IsMatchable).Select(s => new PlanSlot(s.Id, s.Date, s.Start, s.Sport)),
                read.Where(s => !claimed.Contains(s.Id)).Select(s => new DoneSlot(s.Id, s.Date, ParisTime.TimeOf(s.StartedAt), s.Sport)));
            foreach (var (plan, session) in pairs) matched[plan] = session;
            var routines = own.Where(s => s.RoutineId is not null && s.Outcome is null).Select(s => s.RoutineId!.Value).Distinct().ToList();
            foreach (var day in await sport.FinishedPassesAsync(householdId, profile, routines, from, to, ct)) routineDays.Add((day.RoutineId, day.Date));
        }
        var meals = await db.PlannedMeals.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.Date >= from && m.Date <= to && (m.Decision == null || m.Decision == PlannedMeal.Accepted))
            .Select(m => new { m.Id, m.Date, m.Start, m.DurationMinutes }).ToListAsync(ct);
        var workdays = await WorkdayLibrary.StatusesAsync(db, householdId, dates, ct);
        return sessions.Select(s =>
        {
            var routineDone = s.RoutineId is { } routine && s.IsInPlan && s.Outcome is null && routineDays.Contains((routine, s.Date));
            var matchedId = s.IsInPlan && matched.TryGetValue(s.Id, out var m) ? m : (Guid?)null;
            var state = s.StateOn(today, matchedId is not null || routineDone);
            var linked = s.Outcome == PlannedSession.Done ? s.DoneSessionId : matchedId;
            var doneSession = linked is { } l && done.TryGetValue(l, out var d) ? Done(d) : null;
            var doneBy = state != PlannedSession.Done ? null
                : s.Outcome == PlannedSession.Done ? "hand"
                : routineDone ? "routine"
                : doneSession?.Source == "garmin" ? "garmin" : "session";
            var overlaps = state is PlannedSession.NotDone or PlannedMeal.Refused or PlannedMeal.Expired ? []
                : meals.Where(meal => meal.Date == s.Date && Overlap(s.Start, s.DurationMinutes, meal.Start, meal.DurationMinutes))
                    .Select(meal => meal.Id).ToList();
            return new PlannedSessionDto(s.Id, s.Date, s.Start, s.End, s.DurationMinutes, s.Sport, SportPlannerContract.Label(s.Sport),
                s.TemplateId, s.TemplateName, s.RoutineId, s.RoutineName, s.DistanceKm, s.Note, s.RemindMinutesBefore, state, doneBy,
                doneSession, s.OutcomeReason, s.ProposalId, s.RefuseReason, overlaps, workdays.GetValueOrDefault((s.MemberProfileId, s.Date)));
        }).ToList();
    }

    /// <summary>Whether two times of the same day overlap (touching ends do not).</summary>
    public static bool Overlap(TimeOnly aStart, int aMinutes, TimeOnly bStart, int bMinutes) =>
        aStart < bStart.AddMinutes(bMinutes) && bStart < aStart.AddMinutes(aMinutes);

    // Helpers

    private static PlannedSessionDoneDto Done(SportSessionDto s) =>
        new(s.Id, s.Sport, s.SportLabel, s.StartedAt, s.EndedAt, s.DurationMinutes, s.DistanceKm, s.Source);

    private static string PlannedSportCode(string? code)
    {
        var sport = SportPlannerContract.Sport(code).Code;
        if (!SportFamilies.IsPlannable(sport)) throw new ArgumentException("La marche ne se planifie pas : c'est un « en plus ».");
        return sport;
    }

    /// <summary>The values of the request with its content resolved: the template's or routine's name copied, the sport and duration filled.</summary>
    private async Task<(PlannedSessionValues Values, int Duration)> ValuesAsync(Guid householdId, Guid profileId, PlannedSession? current,
        PlannedSessionRequest request, CancellationToken ct)
    {
        string? sportCode = request.Sport;
        int? duration = request.DurationMinutes;
        decimal? distance = request.DistanceKm;
        string? templateName = null, routineName = null;
        if (request.TemplateId is { } templateId)
        {
            var template = await sport.TemplateAsync(householdId, templateId, current?.TemplateId == templateId, ct);
            templateName = template.Name;
            sportCode ??= template.Sport;
            duration ??= Math.Max(MealMoments.MinDuration, (template.DurationMinutes + MealMoments.Step - 1) / MealMoments.Step * MealMoments.Step);
            if (distance is null && sportCode == template.Sport) distance = template.DistanceKm;
        }
        if (request.RoutineId is { } routineId)
        {
            var routines = await sport.RoutineNamesAsync(householdId, profileId, ct);
            routineName = routines.TryGetValue(routineId, out var name) ? name
                : current?.RoutineId == routineId ? current.RoutineName
                : throw new ArgumentException("Routine introuvable pour ce profil.");
            sportCode ??= SportPlannerContract.RoutineSport;
        }
        if (sportCode is null) throw new ArgumentException("Donne le sport de la séance, ou une séance type ou une routine.");
        var code = PlannedSportCode(sportCode);
        return (new PlannedSessionValues(code, request.TemplateId, templateName, request.RoutineId, routineName,
            SportPlannerContract.CheckDistance(code, distance), request.Note, request.RemindMinutesBefore), duration ?? DefaultDuration);
    }

    private async Task<Guid> MainProfileAsync(Guid householdId, CancellationToken ct) =>
        await WorkdayLibrary.MainProfileAsync(db, householdId, ct) ?? throw new ArgumentException("Aucun profil dans ton foyer.");
}
