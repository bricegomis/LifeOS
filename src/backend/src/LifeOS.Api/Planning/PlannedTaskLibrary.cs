using LifeOS.Application.Tasks.Contracts;
using LifeOS.Infrastructure.Persistence;

namespace LifeOS.Api.Planning;

/// <param name="Kind">todo or routine.</param>
/// <param name="At">Its time; none for the strip at the top of the day.</param>
/// <param name="State">open, late or done.</param>
/// <param name="CanTick">It can be ticked now; a later due day of a routine cannot.</param>
/// <param name="PassId">For a routine done: the pass to remove to untick it.</param>
/// <param name="Main">Of the main profile: only its tasks warn when they overlap something.</param>
public sealed record PlannedTaskDto(string Kind, Guid Id, string Title, DateOnly Date, TimeOnly? At, int? DurationMinutes,
    int? RemindMinutesBefore, string State, bool CanTick, Guid? PassId, bool Private, bool Main);

/// <summary>The todos and household routines of the planner (ADR 0050), read through the Tasks contract: nothing is copied here.</summary>
public sealed class PlannedTaskLibrary(LifeOSDbContext db, TaskReadContract tasks)
{
    public async Task<List<PlannedTaskDto>> ListAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) throw new ArgumentException("La fin de la période est avant son début.");
        if (to.DayNumber - from.DayNumber >= MealPlanLibrary.MaxRangeDays) throw new ArgumentException($"Au plus {MealPlanLibrary.MaxRangeDays} jours à la fois.");
        var main = await WorkdayLibrary.MainProfileAsync(db, householdId, ct);
        return (await tasks.PlannerAsync(householdId, from, to, ct)).Select(t => new PlannedTaskDto(t.Kind, t.Id, t.Title, t.Date, t.At,
            t.DurationMinutes, t.RemindMinutesBefore, t.State, t.CanTick, t.PassId, t.Private, t.MemberProfileId == main)).ToList();
    }
}
