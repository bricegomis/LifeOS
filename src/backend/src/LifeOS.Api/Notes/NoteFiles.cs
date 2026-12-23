using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Domain.Notes;
using LifeOS.Infrastructure.Notes;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Notes;

/// <param name="Path">What the text writes to show it: <c>![name](path)</c> for a picture, <c>[name](path)</c> for a PDF.</param>
public sealed record NoteFileDto(Guid Id, string Name, string ContentType, long Size, string Path)
{
    public static NoteFileDto From(NoteFile file) => new(file.Id, file.Name, file.ContentType, file.Size, file.Path);
}

/// <summary>The files of an account's notes (ADR 0046), read and served to their author only.</summary>
public sealed class NoteFiles(LifeOSDbContext db, NoteFileStorage storage, TimeProvider clock, ILogger<NoteFiles> logger)
{
    /// <summary>Attaches a file to a page; its text is written by the caller. Null when the page is not the caller's.</summary>
    public async Task<NoteFileDto?> AddAsync(HouseholdContext owner, Guid pageId, IFormFile upload, CancellationToken ct)
    {
        var page = await Mine(owner).AsNoTracking().SingleOrDefaultAsync(p => p.Id == pageId, ct);
        if (page is null) return null;
        if (page.IsArchived) throw new ArgumentException("Restaure la page avant d'y ajouter un fichier.");
        if (await db.NoteFiles.CountAsync(f => f.PageId == pageId, ct) >= NoteFile.MaxPerPage)
            throw new ArgumentException($"Une page compte au plus {NoteFile.MaxPerPage} fichiers.");
        var stored = await storage.SaveUploadAsync(upload, ct);
        try
        {
            var file = NoteFile.Create(page, upload.FileName, stored.FileName, stored.ContentType, upload.Length, clock.GetUtcNow());
            db.NoteFiles.Add(file);
            await db.SaveChangesAsync(ct);
            return NoteFileDto.From(file);
        }
        catch
        {
            Remove(stored.FileName);
            throw;
        }
    }

    public async Task<IResult> ServeAsync(HouseholdContext owner, Guid id, HttpContext context, CancellationToken ct) =>
        await FindAsync(owner, id, ct) is { } file ? storage.Serve(context, file.FileName, file.ContentType) : Results.NotFound();

    public async Task<bool> DeleteAsync(HouseholdContext owner, Guid id, CancellationToken ct)
    {
        if (await FindAsync(owner, id, ct) is not { } file) return false;
        db.NoteFiles.Remove(file);
        await db.SaveChangesAsync(ct);
        Remove(file.FileName);
        return true;
    }

    /// <summary>
    /// Before pages are deleted for good: a file whose line was moved to a page that stays goes to that page. Returns the stored
    /// files to remove once the pages are gone.
    /// </summary>
    internal async Task<List<string>> LeaveAsync(HouseholdContext owner, IReadOnlyCollection<Guid> pageIds, CancellationToken ct)
    {
        var gone = new List<string>();
        foreach (var file in await db.NoteFiles.Where(f => f.OwnerUserId == owner.UserId && pageIds.Contains(f.PageId)).ToListAsync(ct))
        {
            var path = file.Path;
            var other = await Mine(owner).Where(p => !pageIds.Contains(p.Id) && p.Content.Contains(path)).OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(ct);
            if (other is null) gone.Add(file.FileName);
            else file.MoveTo(other);
        }
        return gone;
    }

    /// <summary>The database no longer points to it: a failure is only logged.</summary>
    internal void Remove(string fileName) => storage.DeleteQuietly(fileName, e => logger.LogError(e, "Unable to remove a note file"));

    private IQueryable<NotePage> Mine(HouseholdContext owner) =>
        db.NotePages.Where(p => p.HouseholdId == owner.HouseholdId && p.OwnerUserId == owner.UserId);

    private Task<NoteFile?> FindAsync(HouseholdContext owner, Guid id, CancellationToken ct) =>
        db.NoteFiles.SingleOrDefaultAsync(f => f.Id == id && f.OwnerUserId == owner.UserId && Mine(owner).Any(p => p.Id == f.PageId), ct);
}
