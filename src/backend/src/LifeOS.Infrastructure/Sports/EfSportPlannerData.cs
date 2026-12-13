using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Sports;

internal sealed class EfSportPlannerData(LifeOSDbContext db) : ISportPlannerData
{
    public Task<SportTemplate?> TemplateAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.SportTemplates.AsNoTracking().SingleOrDefaultAsync(t => t.HouseholdId == householdId && t.Id == id, ct);

    public async Task<IReadOnlyDictionary<Guid, string>> RoutineNamesAsync(Guid householdId, Guid profileId, CancellationToken ct) =>
        await db.Routines.AsNoTracking().Where(r => r.HouseholdId == householdId && r.MemberProfileId == profileId)
            .ToDictionaryAsync(r => r.Id, r => r.Name, ct);

    public void Add(SportSession session) => db.SportSessions.Add(session);
}
