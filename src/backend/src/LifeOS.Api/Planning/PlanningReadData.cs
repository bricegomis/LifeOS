using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LifeOS.Application.Planning.Contracts;

namespace LifeOS.Api.Planning;

/// <summary>The planner's sessions for <see cref="PlanningReadContract"/>, with the state <see cref="SessionPlanLibrary"/> computes on read.</summary>
internal sealed class PlanningReadData(SessionPlanLibrary sessions, LifeOSDbContext db) : IPlanningReadData
{
    public Task<DateTimeOffset?> OutlookFailingSinceAsync(Guid householdId, CancellationToken ct) =>
        db.OutlookConnections.AsNoTracking().Where(c => c.HouseholdId == householdId && c.ProtectedRefreshToken != null)
            .Select(c => c.FailingSince).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PlannedSessionReport>> SessionsAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct) =>
        (await sessions.ListAsync(householdId, from, to, false, ct))
            .Where(s => s.State is not ("pending" or "refused" or "expired"))
            .Select(s => new PlannedSessionReport(s.Id, s.Date, s.Start, s.DurationMinutes, Title(s), s.State, s.RemindMinutesBefore))
            .ToList();

    private static string Title(PlannedSessionDto s) =>
        s.RoutineName ?? s.TemplateName ?? (s.State == "done" && s.DoneSession is { } done ? done.SportLabel : s.SportLabel);
}
