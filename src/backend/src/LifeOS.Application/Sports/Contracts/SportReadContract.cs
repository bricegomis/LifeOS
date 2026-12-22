using LifeOS.Domain.Sports;

namespace LifeOS.Application.Sports.Contracts;

/// <summary>Reads the Sport module needs; implemented by Infrastructure on the sports tables.</summary>
public interface ISportReadData
{
    /// <summary>Sessions dated from <paramref name="from"/> to <paramref name="to"/> included; all profiles when null.</summary>
    /// <summary>How many exercise proposals of Claude wait in the household (ADR 0028).</summary>
    Task<int> ProposalCountAsync(Guid householdId, CancellationToken ct);
    Task<IReadOnlyList<SportSession>> SessionsAsync(Guid householdId, Guid? profileId, DateOnly from, DateOnly to, CancellationToken ct);
    /// <summary>Goals valid on at least one Monday from <paramref name="fromMonday"/> to <paramref name="toMonday"/>.</summary>
    Task<IReadOnlyList<WeeklyGoal>> GoalsAsync(Guid householdId, Guid profileId, DateOnly fromMonday, DateOnly toMonday, CancellationToken ct);
    /// <summary>Names of every template of the household, archived ones included.</summary>
    Task<IReadOnlyDictionary<Guid, string>> TemplateNamesAsync(Guid householdId, CancellationToken ct);
    Task<IReadOnlyList<DailyChallenge>> ChallengesAsync(Guid householdId, Guid profileId, bool activeOnly, CancellationToken ct);
    /// <summary>Sum of the entries per challenge and per day.</summary>
    Task<IReadOnlyDictionary<Guid, Dictionary<DateOnly, int>>> DayTotalsAsync(Guid householdId, IReadOnlyCollection<Guid> challengeIds, CancellationToken ct);
    Task<IReadOnlyList<ChallengeEntry>> EntriesAsync(Guid householdId, IReadOnlyCollection<Guid> challengeIds, DateOnly day, CancellationToken ct);
    Task<IReadOnlyList<ChallengePause>> ChallengePausesAsync(Guid householdId, Guid profileId, CancellationToken ct);
    Task<IReadOnlyList<Routine>> RoutinesAsync(Guid householdId, Guid profileId, CancellationToken ct);
    /// <summary>The asked exercises the household sees (its own and shared ones) by id, archived ones included.</summary>
    Task<IReadOnlyDictionary<Guid, Exercise>> ExercisesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<ExerciseCompletion>> CompletionsAsync(Guid householdId, IReadOnlyCollection<Guid> routineIds, CancellationToken ct);
    /// <summary>Passes of the given routines, all days.</summary>
    Task<IReadOnlyList<RoutineSession>> RoutineSessionsAsync(Guid householdId, IReadOnlyCollection<Guid> routineIds, CancellationToken ct);
    /// <summary>Completions of one exercise in the routines of a profile.</summary>
    Task<IReadOnlyList<ExerciseCompletion>> ExerciseCompletionsAsync(Guid householdId, Guid profileId, Guid exerciseId, CancellationToken ct);
}

/// <summary>
/// Published read contract of the Sport module (ADR 0009, ADR 0013, ADR 0014): week reports, challenge
/// and routine reports and sport days, all computed on read. The screens, the assistant and the future
/// planner read the module through it.
/// </summary>
public sealed class SportReadContract(ISportReadData data, TimeProvider clock)
{
    public DateOnly Today() => SportClock.Today(clock);

    /// <summary>How many exercise proposals of Claude wait in the household (ADR 0028), for « À traiter » (ADR 0034).</summary>
    public Task<int> ProposalCountAsync(Guid householdId, CancellationToken ct) => data.ProposalCountAsync(householdId, ct);

    /// <summary>The <paramref name="count"/> weeks ending with the week of <paramref name="lastDay"/>, oldest first.</summary>
    public async Task<IReadOnlyList<WeekReportDto>> WeeksAsync(Guid householdId, Guid profileId, DateOnly lastDay, int count,
        CancellationToken ct)
    {
        if (count is < 1 or > 104) throw new ArgumentException("Nombre de semaines : 1 à 104.");
        var lastMonday = SportWeek.Monday(lastDay);
        var firstMonday = lastMonday.AddDays(-7 * (count - 1));
        var sessions = await data.SessionsAsync(householdId, profileId, firstMonday, lastMonday.AddDays(6), ct);
        var goals = await data.GoalsAsync(householdId, profileId, firstMonday, lastMonday, ct);
        var names = await data.TemplateNamesAsync(householdId, ct);
        return Enumerable.Range(0, count).Select(i => Report(WeekSummary.Compute(firstMonday.AddDays(7 * i), sessions, goals), names)).ToList();
    }

    /// <summary>Running challenges (or all of them) with streak, totals and a calendar of <paramref name="calendarWeeks"/> weeks.</summary>
    public async Task<IReadOnlyList<ChallengeReportDto>> ChallengesAsync(Guid householdId, Guid profileId, int calendarWeeks,
        bool includeStopped, CancellationToken ct)
    {
        if (calendarWeeks is < 0 or > 53) throw new ArgumentException("Calendrier : 0 à 53 semaines.");
        var today = Today();
        var challenges = await data.ChallengesAsync(householdId, profileId, !includeStopped, ct);
        var ids = challenges.Select(c => c.Id).ToList();
        var totals = await data.DayTotalsAsync(householdId, ids, ct);
        var entries = await data.EntriesAsync(householdId, ids, today, ct);
        var pauses = await data.ChallengePausesAsync(householdId, profileId, ct);
        var pausedSince = pauses.FirstOrDefault(p => p.Covers(today))?.From;
        var calendarFrom = calendarWeeks == 0 ? today : SportWeek.Monday(today).AddDays(-7 * (calendarWeeks - 1));
        return challenges.Select(challenge =>
        {
            var days = totals.GetValueOrDefault(challenge.Id) ?? [];
            return Report(challenge, ChallengeProgress.Compute(challenge, days, today, calendarFrom, pauses),
                ChallengeWeek.Compute(challenge, days, today),
                entries.Where(e => e.ChallengeId == challenge.Id).OrderBy(e => e.LoggedAt).ToList(), today, pausedSince);
        }).ToList();
    }

    /// <summary>Routines with today's passes, streak and a calendar of <paramref name="calendarWeeks"/> weeks.</summary>
    public async Task<IReadOnlyList<RoutineReportDto>> RoutinesAsync(Guid householdId, Guid profileId, int calendarWeeks,
        CancellationToken ct)
    {
        if (calendarWeeks is < 0 or > 53) throw new ArgumentException("Calendrier : 0 à 53 semaines.");
        var today = Today();
        var routines = await data.RoutinesAsync(householdId, profileId, ct);
        var exercises = await data.ExercisesAsync(householdId,
            routines.SelectMany(r => r.Versions).SelectMany(v => v.Lines).Select(l => l.ExerciseId).Distinct().ToList(), ct);
        var ids = routines.Select(r => r.Id).ToList();
        var completions = (await data.CompletionsAsync(householdId, ids, ct)).ToLookup(c => c.SessionId);
        var sessions = (await data.RoutineSessionsAsync(householdId, ids, ct)).ToLookup(s => s.RoutineId);
        var calendarFrom = calendarWeeks == 0 ? today : SportWeek.Monday(today).AddDays(-7 * (calendarWeeks - 1));
        return routines.Select(routine =>
        {
            var own = sessions[routine.Id].ToList();
            IReadOnlyDictionary<Guid, int> Sets(RoutineSession s) => completions[s.Id].ToDictionary(c => c.ExerciseId, c => c.SetsDone);
            var passesByDay = own.GroupBy(s => s.Date).ToDictionary(g => g.Key,
                g => (IReadOnlyList<IReadOnlyDictionary<Guid, int>>)g.Select(Sets).ToList());
            var p = RoutineProgress.Compute(routine, passesByDay, today, calendarFrom);
            return new RoutineReportDto(RoutineDto.From(routine, today, exercises), today, p.PlannedToday, p.DoneToday, p.TotalToday,
                p.PassesToday > 0, p.PassesToday, p.NextPlannedDay, p.Streak, p.Record, p.JokersPerWeek, p.JokersLeftThisWeek,
                own.Where(s => s.Date == today).OrderBy(s => s.StartedAt).Select(s => Session(routine, s, completions[s.Id].ToList())).ToList(),
                p.Calendar.Select(d => new RoutineDayDto(d.Date, d.Done, d.Planned, d.Percent, Status(d.Status), d.Passes)).ToList());
        }).ToList();
    }

    /// <summary>A pass with its ticks; finished when every exercise of that day has all its sets.</summary>
    public static RoutineSessionDto Session(Routine routine, RoutineSession session, IReadOnlyList<ExerciseCompletion> ticks)
    {
        var done = RoutineSession.ExercisesDone(routine, session.Date, ticks.ToDictionary(t => t.ExerciseId, t => t.SetsDone));
        var total = routine.VersionOn(session.Date).Lines.Count;
        var finished = done == total;
        return new RoutineSessionDto(session.Id, session.Date, session.StartedAt, finished ? ticks.Max(t => t.LoggedAt) : null, finished,
            done, total, session.Comment, ticks.OrderBy(t => t.LoggedAt).Select(ExerciseCompletionDto.From).ToList());
    }

    /// <summary>Records of one exercise and its best value and load of each of the last <paramref name="weeks"/> weeks.</summary>
    public async Task<ExerciseProgressDto> ExerciseProgressAsync(Guid householdId, Guid profileId, Guid exerciseId, int weeks,
        CancellationToken ct)
    {
        if (weeks is < 1 or > 104) throw new ArgumentException("Nombre de semaines : 1 à 104.");
        var p = ExerciseProgress.Compute(await data.ExerciseCompletionsAsync(householdId, profileId, exerciseId, ct), Today(), weeks);
        return new ExerciseProgressDto(exerciseId, p.BestValue, p.BestLoadKg, p.DaysDone,
            p.Weeks.Select(w => new ExerciseWeekDto(w.Monday, w.BestValue, w.BestLoadKg)).ToList(),
            p.Recent.Select(ExerciseCompletionDto.From).ToList());
    }

    /// <summary>Sessions per day and per profile, for the future planner.</summary>
    public async Task<IReadOnlyList<SportDayDto>> DaysAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new ArgumentException("Période : 1 à 366 jours.");
        var sessions = await data.SessionsAsync(householdId, null, from, to, ct);
        return sessions.GroupBy(s => (s.Date, s.MemberProfileId)).OrderBy(g => g.Key.Date)
            .Select(g => new SportDayDto(g.Key.Date, g.Key.MemberProfileId,
                g.Select(s => new SportDaySessionDto(s.Id, s.Sport, s.DurationMinutes, s.Calories, s.StartedAt, s.EndedAt)).ToList(),
                g.Sum(s => s.Calories ?? 0), g.All(s => s.Calories is not null)))
            .ToList();
    }

    private static WeekReportDto Report(WeekSummary week, IReadOnlyDictionary<Guid, string> names) => new(
        week.Monday, week.Monday.AddDays(6), week.Sessions.Count, week.DurationMinutes, week.DistanceKm,
        week.Calories, week.SessionsWithoutCalories, week.CaloriesComplete, week.GoalsReached,
        week.Goals.Select(g => new GoalProgressDto(WeeklyGoalDto.From(g.Goal, names), g.Target, g.Achieved, g.Reached, g.Partial)).ToList(),
        week.Sessions.OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.CreatedAt).Select(s => SportSessionDto.From(s, names)).ToList());

    private static ChallengeReportDto Report(DailyChallenge challenge, ChallengeProgress p, ChallengeWeek? week,
        IReadOnlyList<ChallengeEntry> todayEntries, DateOnly today, DateOnly? pausedSince) => new(
        DailyChallengeDto.From(challenge, today), today, p.TodayTotal, p.TodayTarget, p.TodayTotal >= p.TodayTarget,
        p.Streak, p.Record, p.JokersPerWeek, p.JokersLeftThisWeek, p.Total, p.TotalThisYear, p.NextMilestone, p.Milestones,
        todayEntries.Select(ChallengeEntryDto.From).ToList(),
        p.Calendar.Select(d => new ChallengeDayDto(d.Date, d.Total, d.Target, d.Percent, Status(d.Status))).ToList(),
        challenge.IsActive ? pausedSince : null, week is null ? null : ChallengeWeekDto.From(week));

    private static string Status(ChallengeDayStatus status) => status switch
    {
        ChallengeDayStatus.Reached => "reached",
        ChallengeDayStatus.Joker => "joker",
        ChallengeDayStatus.Missed => "missed",
        ChallengeDayStatus.InProgress => "in_progress",
        ChallengeDayStatus.Paused => "paused",
        _ => "not_counted",
    };

    private static string Status(RoutineDayStatus status) => status switch
    {
        RoutineDayStatus.NotPlanned => "not_planned",
        RoutineDayStatus.Done => "done",
        RoutineDayStatus.Joker => "joker",
        RoutineDayStatus.Missed => "missed",
        RoutineDayStatus.InProgress => "in_progress",
        _ => "not_counted",
    };
}
