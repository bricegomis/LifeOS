using LifeOS.Application.Screen.Contracts;
using LifeOS.Domain.Screen;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Screen;

internal sealed class EfScreenReadData(LifeOSDbContext db) : IScreenReadData
{
    public async Task<IReadOnlyList<ScreenTitle>> TitlesAsync(Guid householdId, CancellationToken ct) =>
        await db.ScreenTitles.AsNoTracking().Where(t => t.HouseholdId == householdId).ToListAsync(ct);
}
