using System.ComponentModel.DataAnnotations;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Planning;

/// <param name="Status">office, remote, travel or off.</param>
/// <param name="ProfileId">A profile of the household; none = the main profile.</param>
public sealed record WorkdayRequest(
    DateOnly Date,
    [property: Required, StringLength(10)] string Status,
    [property: StringLength(Workday.MaxNoteLength)] string? Note = null,
    Guid? ProfileId = null);

/// <param name="Main">Whether the profile is the household's main profile, the one the Semainier page shows.</param>
public sealed record WorkdayDto(Guid Id, DateOnly Date, Guid ProfileId, string ProfileName, bool Main, string Status, string StatusLabel,
    string? Note, DateTimeOffset UpdatedAt);

/// <summary>
/// Management code of the workdays (ADR 0039): where each profile works on a day, read and written by the Semainier page and by
/// Claude. Nothing in the app is checked against it; meals and sessions only carry the status of their day.
/// </summary>
public sealed class WorkdayLibrary(LifeOSDbContext db, TimeProvider clock)
{
    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        [Workday.Office] = "Au bureau", [Workday.Remote] = "Télétravail", [Workday.Travel] = "En déplacement", [Workday.Off] = "Congé",
    };

    /// <summary>The workdays of these days, for one profile or every profile of the household.</summary>
    public async Task<List<WorkdayDto>> ListAsync(Guid householdId, DateOnly from, DateOnly to, Guid? profileId, CancellationToken ct)
    {
        if (to < from) throw new ArgumentException("La fin de la période est avant son début.");
        if (to.DayNumber - from.DayNumber >= MealPlanLibrary.MaxRangeDays) throw new ArgumentException($"Au plus {MealPlanLibrary.MaxRangeDays} jours à la fois.");
        var rows = await db.Workdays.AsNoTracking()
            .Where(w => w.HouseholdId == householdId && w.Date >= from && w.Date <= to && (profileId == null || w.MemberProfileId == profileId))
            .OrderBy(w => w.Date).ToListAsync(ct);
        return await ToDtosAsync(householdId, rows, ct);
    }

    /// <summary>Sets the status of a day for a profile (the main one by default), creating or replacing it.</summary>
    public async Task<WorkdayDto> SetAsync(Guid householdId, WorkdayRequest request, CancellationToken ct)
    {
        var profile = await ProfileAsync(householdId, request.ProfileId, ct);
        var now = clock.GetUtcNow();
        var workday = await db.Workdays.SingleOrDefaultAsync(w => w.HouseholdId == householdId && w.MemberProfileId == profile && w.Date == request.Date, ct);
        if (workday is null)
        {
            workday = Workday.Create(householdId, profile, request.Date, request.Status, request.Note, now);
            db.Workdays.Add(workday);
        }
        else workday.Set(request.Status, request.Note, now);
        await db.SaveChangesAsync(ct);
        return (await ToDtosAsync(householdId, [workday], ct))[0];
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var workday = await db.Workdays.SingleOrDefaultAsync(w => w.HouseholdId == householdId && w.Id == id, ct);
        if (workday is null) return false;
        db.Workdays.Remove(workday);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Removes the status of a day for a profile (the main one by default); false when nothing was noted.</summary>
    public async Task<bool> ClearAsync(Guid householdId, DateOnly date, Guid? profileId, CancellationToken ct)
    {
        var profile = await ProfileAsync(householdId, profileId, ct);
        var workday = await db.Workdays.SingleOrDefaultAsync(w => w.HouseholdId == householdId && w.MemberProfileId == profile && w.Date == date, ct);
        if (workday is null) return false;
        db.Workdays.Remove(workday);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>The status of each profile and day between two dates, for the meals' and sessions' DTOs.</summary>
    internal static async Task<Dictionary<(Guid Profile, DateOnly Date), string>> StatusesAsync(LifeOSDbContext db, Guid householdId,
        IReadOnlyCollection<DateOnly> dates, CancellationToken ct)
    {
        if (dates.Count == 0) return [];
        var (from, to) = (dates.Min(), dates.Max());
        var rows = await db.Workdays.AsNoTracking()
            .Where(w => w.HouseholdId == householdId && w.Date >= from && w.Date <= to)
            .Select(w => new { w.MemberProfileId, w.Date, w.Status }).ToListAsync(ct);
        return rows.ToDictionary(w => (w.MemberProfileId, w.Date), w => w.Status);
    }

    /// <summary>The household's main profile: its first one.</summary>
    internal static async Task<Guid?> MainProfileAsync(LifeOSDbContext db, Guid householdId, CancellationToken ct) =>
        await db.MemberProfiles.Where(p => p.HouseholdId == householdId)
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);

    private async Task<Guid> ProfileAsync(Guid householdId, Guid? profileId, CancellationToken ct)
    {
        if (profileId is { } id)
            return await db.MemberProfiles.AnyAsync(p => p.HouseholdId == householdId && p.Id == id, ct) ? id
                : throw new ArgumentException("Profil introuvable dans ton foyer.");
        return await MainProfileAsync(db, householdId, ct) ?? throw new ArgumentException("Aucun profil dans ton foyer.");
    }

    private async Task<List<WorkdayDto>> ToDtosAsync(Guid householdId, IReadOnlyList<Workday> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var names = await db.MemberProfiles.Where(p => p.HouseholdId == householdId).ToDictionaryAsync(p => p.Id, p => p.DisplayName, ct);
        var main = await MainProfileAsync(db, householdId, ct);
        return rows.Select(w => new WorkdayDto(w.Id, w.Date, w.MemberProfileId, names.GetValueOrDefault(w.MemberProfileId, ""),
            w.MemberProfileId == main, w.Status, Labels[w.Status], w.Note, w.UpdatedAt)).ToList();
    }
}
