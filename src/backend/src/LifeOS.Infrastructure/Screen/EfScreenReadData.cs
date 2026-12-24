using LifeOS.Application.Screen.Contracts;
using LifeOS.Domain.Screen;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Screen;

internal sealed class EfScreenReadData(LifeOSDbContext db) : IScreenReadData
{
    public async Task<IReadOnlyList<ScreenTitle>> TitlesAsync(Guid householdId, CancellationToken ct) =>
        // One query per table, as in the library: joined, episodes and ticks multiply each other.
        await db.ScreenTitles.AsNoTracking().AsSplitQuery().Where(t => t.HouseholdId == householdId).ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> ProfileIdsAsync(Guid householdId, CancellationToken ct) =>
        await db.MemberProfiles.AsNoTracking().Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
}
