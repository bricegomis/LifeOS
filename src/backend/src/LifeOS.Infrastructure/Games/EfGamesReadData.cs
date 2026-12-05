using LifeOS.Application.Games.Contracts;
using LifeOS.Domain.Games;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Games;

internal sealed class EfGamesReadData(LifeOSDbContext db) : IGamesReadData
{
    public async Task<IReadOnlyList<BoardGame>> GamesAsync(Guid householdId, CancellationToken ct) =>
        await db.BoardGames.AsNoTracking().Where(g => g.HouseholdId == householdId).ToListAsync(ct);
}
