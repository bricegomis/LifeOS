using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Households;

/// <summary>The profiles of the household core, for the modules that note who did or thought what.</summary>
public sealed class HouseholdProfilesReader(LifeOSDbContext db)
{
    public async Task<HouseholdProfiles> AllAsync(Guid householdId, CancellationToken ct)
    {
        var all = await db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => new { p.Id, p.DisplayName }).ToListAsync(ct);
        return new HouseholdProfiles(all.Select(p => p.Id).ToList(), all.ToDictionary(p => p.Id, p => p.DisplayName));
    }
}

/// <summary>The household's profiles, the main one first, with their names.</summary>
public sealed record HouseholdProfiles(List<Guid> Ids, IReadOnlyDictionary<Guid, string> Names)
{
    public Guid Main => Ids.Count > 0 ? Ids[0] : throw new ArgumentException("Aucun profil dans ton foyer.");

    public IEnumerable<Guid> Others => Ids.Skip(1);

    /// <summary>The profile given, of the household; none = the main profile.</summary>
    public Guid One(Guid? id) => Pick(id is { } given ? [given] : null)[0];

    /// <summary>The profiles given, each of the household; none = the main profile.</summary>
    public List<Guid> Pick(IEnumerable<Guid>? ids)
    {
        var list = ids?.Distinct().ToList() ?? [];
        if (list.Count == 0) return [Main];
        if (list.Any(id => !Ids.Contains(id))) throw new ArgumentException("Profil introuvable dans ton foyer.");
        return list;
    }
}
