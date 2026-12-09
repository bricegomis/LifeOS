using LifeOS.Application.Budget.Contracts;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Infrastructure.Budget;

internal sealed class EfBudgetReadData(LifeOSDbContext db) : IBudgetReadData
{
    public async Task<IReadOnlyDictionary<string, DateOnly>> LastImportedDaysAsync(Guid householdId, Guid ownerUserId, CancellationToken ct) =>
        await db.BudgetOperations.AsNoTracking()
            .Where(o => o.HouseholdId == householdId && o.OwnerUserId == ownerUserId && o.Source == "ofx" && o.Account != null)
            .GroupBy(o => o.Account!)
            .Select(g => new { Account = g.Key, Last = g.Max(o => o.Date) })
            .ToDictionaryAsync(a => a.Account, a => a.Last, ct);
}
