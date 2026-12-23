using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LifeOS.Application.Planning.Contracts;
using LifeOS.Domain.Planning;
using LifeOS.Application.Food.Contracts;

namespace LifeOS.Api.Planning;

/// <summary>The planner's sessions for <see cref="PlanningReadContract"/>, with the state <see cref="SessionPlanLibrary"/> computes on read.</summary>
internal sealed class PlanningReadData(SessionPlanLibrary sessions, MealPlanLibrary meals, LifeOSDbContext db) : IPlanningReadData
{
    public async Task<PlannedMealsCost> MealsCostAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var costs = (await meals.ListAsync(householdId, from, to, false, ct)).Where(m => m.State == "planned").Select(m => m.Cost)
            .OfType<MealCostDto>().ToList();
        return new PlannedMealsCost(from, to, costs.Sum(c => c.Computed), costs.Sum(c => c.Estimated), costs.Count, costs.Count(c => c.Unpriced > 0));
    }

    public Task<DateTimeOffset?> OutlookFailingSinceAsync(Guid householdId, CancellationToken ct) =>
        db.OutlookConnections.AsNoTracking().Where(c => c.HouseholdId == householdId && c.ProtectedRefreshToken != null)
            .Select(c => c.FailingSince).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PlannedSessionReport>> SessionsAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct) =>
        (await sessions.ListAsync(householdId, from, to, false, ct))
            .Where(s => s.State is not ("pending" or "refused" or "expired"))
            .Select(s => new PlannedSessionReport(s.Id, s.Date, s.Start, s.DurationMinutes, Title(s), s.State, s.RemindMinutesBefore))
            .ToList();

    public async Task<PlannedProposalCounts> ProposalCountsAsync(Guid householdId, DateOnly from, CancellationToken ct) => new(
        await db.PlannedMeals.CountAsync(m => m.HouseholdId == householdId && m.Decision == PlannedMeal.Pending && m.Date >= from, ct),
        await db.PlannedSessions.CountAsync(s => s.HouseholdId == householdId && s.Decision == PlannedMeal.Pending && s.Date >= from, ct));

    private static string Title(PlannedSessionDto s) =>
        s.RoutineName ?? s.TemplateName ?? (s.State == "done" && s.DoneSession is { } done ? done.SportLabel : s.SportLabel);
}
