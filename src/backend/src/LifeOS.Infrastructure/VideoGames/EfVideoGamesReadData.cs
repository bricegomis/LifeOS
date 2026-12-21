using LifeOS.Application.VideoGames.Contracts;
using LifeOS.Domain.VideoGames;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.VideoGames;

internal sealed class EfVideoGamesReadData(LifeOSDbContext db) : IVideoGamesReadData
{
    public async Task<IReadOnlyList<VideoGame>> GamesAsync(Guid householdId, CancellationToken ct) =>
        await db.VideoGames.AsNoTracking().Where(g => g.HouseholdId == householdId).ToListAsync(ct);
}
