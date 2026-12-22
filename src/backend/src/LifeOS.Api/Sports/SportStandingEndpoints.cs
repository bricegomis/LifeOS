using System.ComponentModel.DataAnnotations;
using LifeOS.Application.Sports;
using LifeOS.Api.Households;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Sports;

public sealed record RunningStopDto(DateOnly LastRunOn, DateOnly? ResumedOn, int Days, RunningSpike? Spike, string? Reason, string? ReasonLabel);

/// <summary>A distance of the ladder; <see cref="French"/> is null when no solid figure exists (15 km).</summary>
public sealed record RunningDistanceDto(string Code, decimal Km, int Runs, DateOnly? FirstOn, DistanceShare? French);

public sealed record RunningStandingDto(int StopDays, RunningStretch? Current, RunningStretch? Record, IReadOnlyList<RunningStep> Steps,
    IReadOnlyList<RunningDistanceDto> Distances, decimal? LongestKm, RunDay? LongestRecent, decimal? NextLongRunKm,
    IReadOnlyList<RunningWeek> Weeks, int WeeksRun, int WeeksCounted, int WeeklyRunnersPercent, IReadOnlyList<RunningStopDto> Stops, int SpikeCount);

/// <summary><see cref="Position"/> needs the profile's sex and birth date; <see cref="ProfileComplete"/> tells whether they are filled.</summary>
public sealed record Vo2MaxStandingDto(decimal Value, DateOnly Date, decimal Best, decimal First, DateOnly FirstOn, bool ProfileComplete, Vo2MaxPosition? Position);

public sealed record SportVolumeDto(string Sport, string SportLabel, int Minutes, decimal? DistanceKm, int Sessions);

public sealed record ActivityStandingDto(int WeeklyMinutes, IReadOnlyList<ActivityWeek> Weeks, ActivitySummary All, ActivitySummary WithoutWalking,
    int Year, IReadOnlyList<SportVolumeDto> Sports, ActivityShare French);

public sealed record StandingSourcesDto(StandingSource Distances, StandingSource LongRun, StandingSource WeeklyMinutes, StandingSource Activity, StandingSource Vo2Max);

public sealed record SportStandingDto(Guid MemberProfileId, DateOnly Today, RunningStandingDto Running, Vo2MaxStandingDto? Vo2Max,
    ActivityStandingDto Activity, StandingSourcesDto Sources);

public sealed record RunningStopReasonRequest([property: Required, StringLength(20)] string Reason, Guid? MemberProfileId = null);

/// <summary>« Où j'en suis » (ADR 0045): read from the logged sessions; only the reason of a stop is written.</summary>
public static class SportStandingEndpoints
{
    public static IEndpointRouteBuilder MapSportStandingEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/sport/standing").RequireAuthorization().WithTags("Sport");
        g.MapGet("/", async (Guid? profileId, HouseholdContext household, SportStandingLibrary standing, CancellationToken ct) =>
            Results.Ok(await standing.GetAsync(household.HouseholdId, profileId, ct))).Produces<SportStandingDto>();
        g.MapPut("/stops/{lastRunOn}", async (DateOnly lastRunOn, RunningStopReasonRequest request, HouseholdContext household,
                SportStandingLibrary standing, CancellationToken ct) =>
            await standing.SetStopReasonAsync(household.HouseholdId, request.MemberProfileId, lastRunOn, request.Reason, ct) is { } stop
                ? Results.Ok(stop) : Results.NotFound())
            .Produces<RunningStopDto>().ProducesValidationProblem().Produces(StatusCodes.Status404NotFound);
        g.MapDelete("/stops/{lastRunOn}", async (DateOnly lastRunOn, Guid? profileId, HouseholdContext household, SportStandingLibrary standing,
                CancellationToken ct) =>
            await standing.SetStopReasonAsync(household.HouseholdId, profileId, lastRunOn, null, ct) is { } stop
                ? Results.Ok(stop) : Results.NotFound())
            .Produces<RunningStopDto>().Produces(StatusCodes.Status404NotFound);
        return app;
    }
}

/// <summary>« Où j'en suis », shared by the endpoints and the assistant tools; rules in <see cref="RunningStanding"/> and <see cref="ActivityStanding"/>.</summary>
public sealed class SportStandingLibrary(LifeOSDbContext db, SportProfiles profiles, StandingReferenceData references, TimeProvider clock)
{
    public async Task<SportStandingDto> GetAsync(Guid householdId, Guid? profileId, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var today = SportClock.Today(clock);
        var reference = references.Reference;
        var activityFrom = ActivityStanding.From(today);
        var sessions = await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == profile && s.Date >= activityFrom && s.Date <= today)
            .Select(s => new ActivityDay(s.Date, s.Sport, s.DurationMinutes, s.DistanceKm)).ToListAsync(ct);

        return new SportStandingDto(profile, today, await RunningAsync(householdId, profile, today, ct), await Vo2MaxAsync(householdId, profile, today, ct),
            Activity(ActivityStanding.Compute(sessions, today), reference.Activity),
            new StandingSourcesDto(reference.DistancesSource, reference.LongRunSource, reference.WeeklyMinutesSource, reference.ActivitySource, reference.Vo2MaxSource));
    }

    /// <summary>Writes the reason of a stop, or clears it when null; null when no stop starts after a run of that day.</summary>
    public async Task<RunningStopDto?> SetStopReasonAsync(Guid householdId, Guid? profileId, DateOnly lastRunOn, string? reason, CancellationToken ct)
    {
        var profile = await profiles.ResolveAsync(householdId, profileId, ct);
        var standing = RunningStanding.Compute(await RunsAsync(householdId, profile, ct), SportClock.Today(clock));
        if (standing.Stops.FirstOrDefault(s => s.LastRunOn == lastRunOn) is not { } stop) return null;
        var row = await db.RunningStopReasons.SingleOrDefaultAsync(
            r => r.HouseholdId == householdId && r.MemberProfileId == profile && r.LastRunOn == lastRunOn, ct);
        if (reason is null)
        {
            if (row is not null) db.RunningStopReasons.Remove(row);
        }
        else if (row is null) db.RunningStopReasons.Add(RunningStopReason.Create(householdId, profile, lastRunOn, reason));
        else row.Set(reason);
        await db.SaveChangesAsync(ct);
        return Stop(stop, reason);
    }

    private async Task<RunningStandingDto> RunningAsync(Guid householdId, Guid profile, DateOnly today, CancellationToken ct)
    {
        var reference = references.Reference;
        var s = RunningStanding.Compute(await RunsAsync(householdId, profile, ct), today);
        var reasons = await db.RunningStopReasons.AsNoTracking().Where(r => r.HouseholdId == householdId && r.MemberProfileId == profile)
            .ToDictionaryAsync(r => r.LastRunOn, r => r.Reason, ct);
        return new RunningStandingDto(RunningStanding.StopDays, s.Current, s.Record, s.Steps,
            s.Distances.Select(d => new RunningDistanceDto(d.Code, d.Km, d.Runs, d.FirstOn, reference.Distances.FirstOrDefault(f => f.Code == d.Code))).ToList(),
            s.LongestKm, s.LongestRecent, s.NextLongRunKm, s.Weeks, s.WeeksRun, s.WeeksCounted, reference.WeeklyRunnersPercent,
            s.Stops.Select(stop => Stop(stop, reasons.GetValueOrDefault(stop.LastRunOn))).ToList(), s.SpikeCount);
    }

    private async Task<List<RunDay>> RunsAsync(Guid householdId, Guid profile, CancellationToken ct) =>
        await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.MemberProfileId == profile && s.Sport == "running")
            .Select(s => new RunDay(s.Date, s.DistanceKm)).ToListAsync(ct);

    private async Task<Vo2MaxStandingDto?> Vo2MaxAsync(Guid householdId, Guid profile, DateOnly today, CancellationToken ct)
    {
        var measures = await db.Vo2MaxMeasures.AsNoTracking()
            .Where(m => m.HouseholdId == householdId && m.MemberProfileId == profile && m.Sport == "running")
            .OrderBy(m => m.Date).Select(m => new { m.Date, m.Value }).ToListAsync(ct);
        if (measures.Count == 0) return null;
        var who = await db.MemberProfiles.AsNoTracking().Where(p => p.Id == profile && p.HouseholdId == householdId)
            .Select(p => new { p.Sex, p.BirthDate }).SingleAsync(ct);
        var last = measures[^1];
        return new Vo2MaxStandingDto(last.Value, last.Date, measures.Max(m => m.Value), measures[0].Value, measures[0].Date,
            who.Sex is not null && who.BirthDate is not null, references.Position(last.Value, who.Sex, Age(who.BirthDate, today)));
    }

    private static int? Age(DateOnly? birthDate, DateOnly today) => birthDate is not { } born ? null
        : today.Year - born.Year - (born.AddYears(today.Year - born.Year) > today ? 1 : 0);

    private static ActivityStandingDto Activity(ActivityStanding a, ActivityShare french) => new(ActivityStanding.WeeklyMinutes, a.Weeks, a.All, a.WithoutWalking,
        a.Year, a.Sports.Select(v => new SportVolumeDto(v.Sport, SportCatalog.Sports.GetValueOrDefault(v.Sport, v.Sport), v.Minutes,
            SportCatalog.HasDistance(v.Sport) ? v.DistanceKm : null, v.Sessions)).ToList(), french);

    private static RunningStopDto Stop(RunningStop s, string? reason) =>
        new(s.LastRunOn, s.ResumedOn, s.Days, s.Spike, reason, reason is null ? null : RunningStopReason.Reasons[reason]);
}
