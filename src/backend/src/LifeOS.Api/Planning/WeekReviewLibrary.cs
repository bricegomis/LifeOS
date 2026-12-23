using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Application.Health.Contracts;
using LifeOS.Application.Households;
using LifeOS.Application.Planning;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Households;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Planning;

public sealed record WeekNoteRequest([property: StringLength(WeekReview.MaxNoteLength)] string? Note);

public sealed record ReviewSportLine(string Sport, string Label, int Sessions, int Minutes, decimal DistanceKm);

/// <param name="Planned">Sessions of the plan this week; <paramref name="PlannedDone"/> of them done, <paramref name="Upcoming"/> still to do.</param>
public sealed record ReviewSport(int Sessions, int Minutes, decimal DistanceKm, IReadOnlyList<ReviewSportLine> BySport, int Planned,
    int PlannedDone, int Upcoming, int PreviousSessions, int PreviousMinutes);

/// <param name="Nights">Nights with a measured sleep; averages are null without any.</param>
public sealed record ReviewSleep(int Nights, int? AverageSeconds, int? AverageScore, DateOnly? ShortestDate, int? ShortestSeconds,
    int? RestingHeartRate, int? Hrv, int? PreviousAverageSeconds, int? PreviousAverageScore);

/// <param name="Skipped">Meals noted « pas pris »; the others count as eaten once their time has passed.</param>
public sealed record ReviewMeals(int Planned, int Skipped);

/// <param name="Late">Open todos late today; null for a past week.</param>
public sealed record ReviewTasks(int Todos, int Routines, int? Late, int PreviousTodos, int PreviousRoutines);

/// <param name="Current">The week is the one running (Paris).</param>
/// <param name="Sport">Null when the usage is switched off (ADR 0044), like the other blocks.</param>
public sealed record WeekReviewDto(DateOnly Monday, DateOnly Sunday, bool Current, string Note, string Comment, DateTimeOffset? CommentedAt,
    ReviewSport? Sport, ReviewSleep? Sleep, ReviewMeals? Meals, ReviewTasks? Tasks);

/// <summary>
/// The week's review (ADR 0048) of the account and the household's main profile: figures computed on read from the planner and
/// the published read contracts of Sport, Health and Tasks, next to the stored note and Claude's comment.
/// </summary>
public sealed class WeekReviewLibrary(LifeOSDbContext db, MealPlanLibrary meals, SessionPlanLibrary sessions, SportReadContract sport,
    HealthReadContract health, TaskReadContract tasks, AccountUsages usages, TimeProvider clock)
{
    /// <summary>The Monday of the week of a day, of the running week without one.</summary>
    public DateOnly MondayOf(DateOnly? day)
    {
        var date = day ?? PlanningClock.Today(clock);
        return date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
    }

    public async Task<WeekReviewDto> GetAsync(HouseholdContext household, DateOnly monday, CancellationToken ct)
    {
        Check(monday);
        var (today, sunday) = (PlanningClock.Today(clock), monday.AddDays(6));
        var current = monday == MondayOf(today);
        var off = await usages.OffAsync(household.UserId, ct);
        var profile = await WorkdayLibrary.MainProfileAsync(db, household.HouseholdId, ct);
        var row = await db.WeekReviews.AsNoTracking().FirstOrDefaultAsync(r =>
            r.HouseholdId == household.HouseholdId && r.OwnerUserId == household.UserId && r.Monday == monday, ct);
        return new WeekReviewDto(monday, sunday, current, row?.Note ?? "", row?.Comment ?? "", row?.CommentedAt,
            off.Contains(Usages.Sport) || profile is null ? null : await SportAsync(household.HouseholdId, profile.Value, monday, ct),
            off.Contains(Usages.Health) ? null : await SleepAsync(household, monday, ct),
            off.Contains(Usages.Food) ? null : await MealsAsync(household.HouseholdId, monday, ct),
            off.Contains(Usages.Tasks) || profile is null ? null : await TasksAsync(household.HouseholdId, profile.Value, monday, current, ct));
    }

    public async Task<WeekReviewDto> SetNoteAsync(HouseholdContext household, DateOnly monday, string? note, CancellationToken ct)
    {
        (await RowAsync(household, monday, ct)).SetNote(note);
        await db.SaveChangesAsync(ct);
        return await GetAsync(household, monday, ct);
    }

    public async Task<WeekReviewDto> SetCommentAsync(HouseholdContext household, DateOnly monday, string? comment, CancellationToken ct)
    {
        (await RowAsync(household, monday, ct)).SetComment(comment, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await GetAsync(household, monday, ct);
    }

    private void Check(DateOnly monday)
    {
        if (monday.DayOfWeek != DayOfWeek.Monday) throw new ArgumentException("La semaine se désigne par son lundi.");
        if (monday > MondayOf(null)) throw new ArgumentException("Cette semaine n'a pas commencé.");
    }

    private async Task<WeekReview> RowAsync(HouseholdContext household, DateOnly monday, CancellationToken ct)
    {
        Check(monday);
        var row = await db.WeekReviews.FirstOrDefaultAsync(r =>
            r.HouseholdId == household.HouseholdId && r.OwnerUserId == household.UserId && r.Monday == monday, ct);
        if (row is null) db.WeekReviews.Add(row = WeekReview.Create(household.HouseholdId, household.UserId, monday));
        return row;
    }

    private async Task<ReviewSport> SportAsync(Guid householdId, Guid profileId, DateOnly monday, CancellationToken ct)
    {
        var weeks = await sport.WeeksAsync(householdId, profileId, monday, 2, ct);
        var (previous, week) = (weeks[0], weeks[1]);
        var plan = (await sessions.ListAsync(householdId, monday, monday.AddDays(6), false, ct))
            .Where(s => s.State is not ("pending" or "refused" or "expired")).ToList();
        var bySport = week.Sessions.GroupBy(s => (s.Sport, s.SportLabel))
            .Select(g => new ReviewSportLine(g.Key.Sport, g.Key.SportLabel, g.Count(), g.Sum(s => s.DurationMinutes), g.Sum(s => s.DistanceKm ?? 0)))
            .OrderByDescending(l => l.Minutes).ThenBy(l => l.Label).ToList();
        return new ReviewSport(week.SessionCount, week.DurationMinutes, week.DistanceKm, bySport, plan.Count,
            plan.Count(s => s.State == "done"), plan.Count(s => s.State == "planned"), previous.SessionCount, previous.DurationMinutes);
    }

    private async Task<ReviewSleep> SleepAsync(HouseholdContext household, DateOnly monday, CancellationToken ct)
    {
        var days = await health.SleepAndRecoveryAsync(household.HouseholdId, household.UserId, monday.AddDays(-7), monday.AddDays(6), ct);
        var week = days.Where(d => d.Date >= monday).ToList();
        var nights = week.Where(d => d.SleepSeconds is > 0).ToList();
        var previous = days.Where(d => d.Date < monday).ToList();
        var shortest = nights.MinBy(d => d.SleepSeconds);
        return new ReviewSleep(nights.Count, Average(nights.Select(d => d.SleepSeconds)), Average(week.Select(d => d.SleepScore)),
            shortest?.Date, shortest?.SleepSeconds, Average(week.Select(d => d.RestingHeartRate)), Average(week.Select(d => d.HrvNightAverage)),
            Average(previous.Where(d => d.SleepSeconds is > 0).Select(d => d.SleepSeconds)), Average(previous.Select(d => d.SleepScore)));
    }

    private async Task<ReviewMeals> MealsAsync(Guid householdId, DateOnly monday, CancellationToken ct)
    {
        var planned = (await meals.ListAsync(householdId, monday, monday.AddDays(6), false, ct))
            .Where(m => m.State == "planned" && !m.Nothing).ToList();
        return new ReviewMeals(planned.Count, planned.Count(m => m.Skipped));
    }

    private async Task<ReviewTasks> TasksAsync(Guid householdId, Guid profileId, DateOnly monday, bool current, CancellationToken ct)
    {
        var done = (await tasks.DaysAsync(householdId, monday.AddDays(-7), monday.AddDays(6), ct)).Where(d => d.MemberProfileId == profileId)
            .SelectMany(d => d.Done.Select(t => (d.Date, t.Kind))).ToList();
        int Count(string kind, bool previous) => done.Count(t => t.Kind == kind && (t.Date < monday) == previous);
        int? late = current ? (await tasks.OpenTodosAsync(householdId, ct)).Count(t => t.MemberProfileId == profileId && t.IsLate) : null;
        return new ReviewTasks(Count("todo", false), Count("routine", false), late, Count("todo", true), Count("routine", true));
    }

    private static int? Average(IEnumerable<int?> values)
    {
        var known = values.OfType<int>().ToList();
        return known.Count == 0 ? null : (int)Math.Round(known.Average(), MidpointRounding.AwayFromZero);
    }
}
