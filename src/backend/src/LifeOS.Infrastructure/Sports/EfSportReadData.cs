using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Sports;

internal sealed class EfSportReadData(LifeOSDbContext db) : ISportReadData
{
    public Task<int> ProposalCountAsync(Guid householdId, CancellationToken ct) =>
        db.ExerciseProposals.CountAsync(p => p.HouseholdId == householdId, ct);

    public async Task<IReadOnlyList<SportSession>> SessionsAsync(Guid householdId, Guid? profileId, DateOnly from, DateOnly to, CancellationToken ct) =>
        await db.SportSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && s.Date >= from && s.Date <= to)
            .Where(s => profileId == null || s.MemberProfileId == profileId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WeeklyGoal>> GoalsAsync(Guid householdId, Guid profileId, DateOnly fromMonday, DateOnly toMonday, CancellationToken ct) =>
        await db.WeeklyGoals.AsNoTracking()
            .Where(g => g.HouseholdId == householdId && g.MemberProfileId == profileId)
            .Where(g => g.ValidFrom <= toMonday && (g.ValidUntil == null || g.ValidUntil > fromMonday))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, string>> TemplateNamesAsync(Guid householdId, CancellationToken ct) =>
        await db.SportTemplates.AsNoTracking().Where(t => t.HouseholdId == householdId).ToDictionaryAsync(t => t.Id, t => t.Name, ct);

    public async Task<IReadOnlyList<DailyChallenge>> ChallengesAsync(Guid householdId, Guid profileId, bool activeOnly, CancellationToken ct) =>
        await db.DailyChallenges.AsNoTracking()
            .Where(c => c.HouseholdId == householdId && c.MemberProfileId == profileId)
            .Where(c => !activeOnly || c.StoppedOn == null)
            .OrderBy(c => c.StartedOn).ThenBy(c => c.Name)
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, Dictionary<DateOnly, int>>> DayTotalsAsync(Guid householdId, IReadOnlyCollection<Guid> challengeIds, CancellationToken ct)
    {
        var rows = await db.ChallengeEntries.AsNoTracking()
            .Where(e => e.HouseholdId == householdId && challengeIds.Contains(e.ChallengeId))
            .GroupBy(e => new { e.ChallengeId, e.Date })
            .Select(g => new { g.Key.ChallengeId, g.Key.Date, Total = g.Sum(e => e.Quantity) })
            .ToListAsync(ct);
        return rows.GroupBy(r => r.ChallengeId).ToDictionary(g => g.Key, g => g.ToDictionary(r => r.Date, r => r.Total));
    }

    public async Task<IReadOnlyList<ChallengeEntry>> EntriesAsync(Guid householdId, IReadOnlyCollection<Guid> challengeIds, DateOnly day, CancellationToken ct) =>
        await db.ChallengeEntries.AsNoTracking()
            .Where(e => e.HouseholdId == householdId && challengeIds.Contains(e.ChallengeId) && e.Date == day)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ChallengePause>> ChallengePausesAsync(Guid householdId, Guid profileId, CancellationToken ct) =>
        await db.ChallengePauses.AsNoTracking().Where(p => p.HouseholdId == householdId && p.MemberProfileId == profileId).ToListAsync(ct);

    public async Task<IReadOnlyList<Routine>> RoutinesAsync(Guid householdId, Guid profileId, CancellationToken ct) =>
        await db.Routines.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.MemberProfileId == profileId)
            .OrderBy(r => r.StartedOn).ThenBy(r => r.Name)
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, Exercise>> ExercisesAsync(Guid householdId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Exercises.AsNoTracking().Where(e => (e.HouseholdId == householdId || e.HouseholdId == null) && ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);

    public async Task<IReadOnlyList<ExerciseCompletion>> CompletionsAsync(Guid householdId, IReadOnlyCollection<Guid> routineIds, CancellationToken ct) =>
        await db.ExerciseCompletions.AsNoTracking()
            .Where(c => c.HouseholdId == householdId && c.RoutineId != null && routineIds.Contains(c.RoutineId.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<RoutineSession>> RoutineSessionsAsync(Guid householdId, IReadOnlyCollection<Guid> routineIds, CancellationToken ct) =>
        await db.RoutineSessions.AsNoTracking()
            .Where(s => s.HouseholdId == householdId && routineIds.Contains(s.RoutineId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ExerciseCompletion>> ExerciseCompletionsAsync(Guid householdId, Guid profileId, Guid exerciseId, CancellationToken ct) =>
        await db.ExerciseCompletions.AsNoTracking()
            .Where(c => c.HouseholdId == householdId && c.ExerciseId == exerciseId && c.MemberProfileId == profileId)
            .ToListAsync(ct);
}
