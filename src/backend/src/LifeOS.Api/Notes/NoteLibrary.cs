using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Households;
using LifeOS.Domain.Common;
using LifeOS.Domain.Notes;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Notes;

/// <param name="Id">Chosen by a device writing offline: the same note sent twice is created once.</param>
/// <param name="Inbox">In « À trier »; ignored under a parent.</param>
public sealed record NoteCreateRequest(
    [property: StringLength(NotePage.MaxTitleLength)] string? Title = null,
    [property: StringLength(NotePage.MaxContentLength)] string? Content = null,
    [property: StringLength(NotePage.MaxIconLength)] string? Icon = null,
    IReadOnlyList<string>? Tags = null,
    Guid? ParentId = null,
    Guid? ProjectId = null,
    bool Inbox = false,
    Guid? Id = null);

/// <param name="Version">The version this text was written from: refused (409) when the note changed since.</param>
public sealed record NoteWriteRequest(
    [property: StringLength(NotePage.MaxTitleLength)] string? Title,
    [property: StringLength(NotePage.MaxContentLength)] string? Content,
    [property: StringLength(NotePage.MaxIconLength)] string? Icon,
    IReadOnlyList<string>? Tags,
    int Version);

public sealed record NoteMoveRequest(Guid? ParentId);

public sealed record NoteFavoriteRequest(bool Favorite);

public sealed record NoteProjectRequest(Guid? ProjectId);

/// <param name="Name">The title, else the first line, else « Sans titre ».</param>
public sealed record NoteSummaryDto(Guid Id, Guid? ParentId, string Title, string Name, string? Icon, IReadOnlyList<string> Tags, bool IsFavorite,
    bool IsInbox, DateTimeOffset? ArchivedAt, Guid? ProjectId, string? Excerpt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record NoteRefDto(Guid Id, string Name, string? Icon, bool IsArchived);

/// <param name="Excerpt">The line that holds the link.</param>
public sealed record NoteBacklinkDto(Guid Id, string Name, string? Icon, string? Excerpt);

/// <param name="Links">The pages its links point to, with their current title.</param>
/// <param name="Files">Pictures and PDF files attached to the page, shown in the text or not.</param>
/// <param name="WantsLinkTitle">A lone link whose page title is being read.</param>
public sealed record NoteDto(Guid Id, Guid? ParentId, string Title, string Name, string Content, string? Icon, IReadOnlyList<string> Tags,
    bool IsFavorite, bool IsInbox, DateTimeOffset? ArchivedAt, Guid? ProjectId, bool WantsLinkTitle, int Version, DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt, IReadOnlyList<NoteRefDto> Ancestors, IReadOnlyList<NoteRefDto> Children, IReadOnlyList<NoteBacklinkDto> Backlinks,
    IReadOnlyList<NoteRefDto> Links, IReadOnlyList<NoteFileDto> Files);

/// <summary>
/// The notes of an account (ADR 0046), shared by the endpoints and the assistant tools; rules in <see cref="NotePage"/>. Every
/// query filters on the household and the owner: a null result means "not one of this account's notes".
/// </summary>
public sealed class NoteLibrary(LifeOSDbContext db, LinkTitleSignal linkTitles, NoteFiles files, TimeProvider clock)
{
    public const int MaxSearchResults = 50;
    private const string Changed = "Cette page a été modifiée ailleurs.";

    /// <param name="state">active (default, « À trier » included), inbox, favorites, archived or all.</param>
    public async Task<List<NoteSummaryDto>> ListAsync(HouseholdContext owner, string? query, string? tag, Guid? projectId, string? state, CancellationToken ct)
    {
        var pages = Mine(owner).AsNoTracking();
        pages = (string.IsNullOrWhiteSpace(state) ? "active" : state.Trim()) switch
        {
            "active" => pages.Where(p => p.ArchivedAt == null),
            "inbox" => pages.Where(p => p.ArchivedAt == null && p.IsInbox),
            "favorites" => pages.Where(p => p.ArchivedAt == null && p.IsFavorite),
            "archived" => pages.Where(p => p.ArchivedAt != null),
            "all" => pages,
            _ => throw new ArgumentException("État : active, inbox, favorites, archived ou all."),
        };
        if (projectId is { } project) pages = pages.Where(p => p.ProjectId == project);
        var words = SearchText.Normalize(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        // Only signs were typed (« % »): nothing to look for.
        if (words.Length == 0 && !string.IsNullOrWhiteSpace(query)) return [];
        foreach (var word in words) pages = pages.Where(p => p.Search.Contains(word));

        if (words.Length == 0)
        {
            var all = await pages.Select(p => new { Page = p, Start = p.Content.Substring(0, 600) }).Select(x => new NoteSummaryDto(x.Page.Id,
                x.Page.ParentId, x.Page.Title, x.Start, x.Page.Icon, x.Page.Tags, x.Page.IsFavorite, x.Page.IsInbox, x.Page.ArchivedAt,
                x.Page.ProjectId, null, x.Page.CreatedAt, x.Page.UpdatedAt)).ToListAsync(ct);
            return all.Where(p => HasTag(p.Tags, tag))
                .Select(p => p with { Name = NoteText.NameOf(p.Title, p.Name), Excerpt = NoteText.Excerpt(p.Title, p.Name) })
                .OrderByDescending(p => p.UpdatedAt).ToList();
        }

        // The notes whose title holds the words come first, then the latest.
        var hits = await pages.Select(p => new { p.Id, p.Title, p.Tags, p.UpdatedAt }).ToListAsync(ct);
        var ranked = hits.Where(p => HasTag(p.Tags, tag))
            .OrderByDescending(p => SearchText.Matches(query, p.Title)).ThenByDescending(p => p.UpdatedAt)
            .Take(MaxSearchResults).Select(p => p.Id).ToList();
        var found = await Mine(owner).AsNoTracking().Where(p => ranked.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        return ranked.Where(found.ContainsKey).Select(id => found[id]).Select(p => new NoteSummaryDto(p.Id, p.ParentId, p.Title,
            NoteText.NameOf(p.Title, p.Content), p.Icon, p.Tags, p.IsFavorite, p.IsInbox, p.ArchivedAt, p.ProjectId,
            NoteText.Around(p.Title, p.Content, words), p.CreatedAt, p.UpdatedAt)).ToList();
    }

    public async Task<List<string>> TagsAsync(HouseholdContext owner, CancellationToken ct) =>
        (await Mine(owner).Where(p => p.ArchivedAt == null).Select(p => p.Tags).ToListAsync(ct))
            .SelectMany(tags => tags).GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First()).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<NoteDto?> GetAsync(HouseholdContext owner, Guid id, CancellationToken ct) =>
        await FindAsync(owner, id, ct) is { } page ? await DetailAsync(page, ct) : null;

    public async Task<NoteDto> CreateAsync(HouseholdContext owner, NoteCreateRequest r, CancellationToken ct)
    {
        if (r.Id is { } given && await FindAsync(owner, given, ct) is { } known) return await DetailAsync(known, ct);
        var parent = await ParentAsync(owner, r.ParentId, ct);
        var page = NotePage.Create(r.Id, owner.HouseholdId, owner.UserId, r.Title, r.Content, r.Icon, r.Tags, r.Inbox && parent is null, clock.GetUtcNow());
        if (parent is not null) page.MoveUnder(parent, _ => null);
        page.SetProject(r.ProjectId);
        db.NotePages.Add(page);
        await SaveTextAsync(page, titleChanged: true, ct);
        if (page.WantsLinkTitle) linkTitles.Ring();
        return await DetailAsync(page, ct);
    }

    public Task<NoteDto?> WriteAsync(HouseholdContext owner, Guid id, NoteWriteRequest r, CancellationToken ct) =>
        ChangeTextAsync(owner, id, r.Version, (page, now) => page.Write(r.Title, r.Content, r.Icon, r.Tags, now), ct);

    /// <summary>Applies a change of text; with a <paramref name="version"/>, refused when the note changed since.</summary>
    public async Task<NoteDto?> ChangeTextAsync(HouseholdContext owner, Guid id, int? version, Action<NotePage, DateTimeOffset> change, CancellationToken ct)
    {
        var page = await FindAsync(owner, id, ct);
        if (page is null) return null;
        if (version is { } expected && expected != page.Version) throw new DbUpdateConcurrencyException(Changed);
        var title = page.Title;
        change(page, clock.GetUtcNow());
        await SaveTextAsync(page, title != page.Title, ct);
        return await DetailAsync(page, ct);
    }

    /// <summary>Under an active page of the account, or at the first level; the subpages follow.</summary>
    public async Task<NoteDto?> MoveAsync(HouseholdContext owner, Guid id, Guid? parentId, CancellationToken ct)
    {
        var page = await FindAsync(owner, id, ct);
        if (page is null) return null;
        if (page.IsArchived) throw new ArgumentException("Restaure la page avant de la déplacer.");
        var parent = await ParentAsync(owner, parentId, ct);
        // Two moves at once could each be right and close a loop together: one at a time for an account.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({owner.UserId.ToString()}, 46))", ct);
        var parents = await Mine(owner).Select(p => new { p.Id, p.ParentId }).ToDictionaryAsync(p => p.Id, p => p.ParentId, ct);
        page.MoveUnder(parent, parents.GetValueOrDefault);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await DetailAsync(page, ct);
    }

    public Task<NoteDto?> SetFavoriteAsync(HouseholdContext owner, Guid id, bool favorite, CancellationToken ct) =>
        ChangeAsync(owner, id, page => page.SetFavorite(favorite), ct);

    public Task<NoteDto?> SetProjectAsync(HouseholdContext owner, Guid id, Guid? projectId, CancellationToken ct) =>
        ChangeAsync(owner, id, page => page.SetProject(projectId), ct);

    /// <summary>Archives the page with its subpages.</summary>
    public async Task<NoteDto?> ArchiveAsync(HouseholdContext owner, Guid id, CancellationToken ct)
    {
        var tree = await SubTreeAsync(owner, id, ct);
        if (tree.Count == 0) return null;
        var now = clock.GetUtcNow();
        foreach (var page in tree) page.Archive(now);
        await db.SaveChangesAsync(ct);
        return await DetailAsync(tree[0], ct);
    }

    /// <summary>Restores the page with the subpages archived at the same time; at the first level when its parent stays archived.</summary>
    public async Task<NoteDto?> RestoreAsync(HouseholdContext owner, Guid id, CancellationToken ct)
    {
        var tree = await SubTreeAsync(owner, id, ct);
        if (tree.Count == 0) return null;
        var page = tree[0];
        if (page.ArchivedAt is { } moment)
        {
            if (page.ParentId is { } parent && await Mine(owner).AnyAsync(p => p.Id == parent && p.ArchivedAt != null, ct)) page.Detach();
            var restored = new HashSet<Guid>();
            foreach (var item in tree)
            {
                if (item != page && (item.ArchivedAt != moment || !restored.Contains(item.ParentId!.Value))) continue;
                item.Restore();
                restored.Add(item.Id);
            }
            await db.SaveChangesAsync(ct);
        }
        return await DetailAsync(page, ct);
    }

    /// <summary>
    /// Deletes an archived page for good, with its subpages. Offered by the application only, never by an assistant tool. The
    /// links to it become titles to create again.
    /// </summary>
    public async Task<bool> DeleteAsync(HouseholdContext owner, Guid id, CancellationToken ct)
    {
        var tree = await SubTreeAsync(owner, id, ct);
        if (tree.Count == 0) return false;
        if (tree.Any(page => !page.IsArchived)) throw new ArgumentException("Archive la page avant de la supprimer définitivement.");
        var ids = tree.Select(page => page.Id).ToList();
        var sources = await db.NoteLinks.Where(l => l.OwnerUserId == owner.UserId && l.TargetId != null && ids.Contains(l.TargetId.Value)
            && !ids.Contains(l.SourceId)).Select(l => l.SourceId).Distinct().ToListAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var stored = await files.LeaveAsync(owner, ids, ct);
        // Files that follow their line leave first: the database deletes those still on the pages.
        await db.SaveChangesAsync(ct);
        db.NotePages.RemoveRange(tree);
        await db.SaveChangesAsync(ct);
        foreach (var source in await Mine(owner).Where(p => sources.Contains(p.Id)).ToListAsync(ct)) await LinkAsync(source, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        foreach (var file in stored) files.Remove(file);
        return true;
    }

    private IQueryable<NotePage> Mine(HouseholdContext owner) =>
        db.NotePages.Where(p => p.HouseholdId == owner.HouseholdId && p.OwnerUserId == owner.UserId);

    private Task<NotePage?> FindAsync(HouseholdContext owner, Guid id, CancellationToken ct) => Mine(owner).SingleOrDefaultAsync(p => p.Id == id, ct);

    private async Task<NoteDto?> ChangeAsync(HouseholdContext owner, Guid id, Action<NotePage> change, CancellationToken ct)
    {
        var page = await FindAsync(owner, id, ct);
        if (page is null) return null;
        change(page);
        await SaveAsync(ct);
        return await DetailAsync(page, ct);
    }

    private async Task<Guid?> ParentAsync(HouseholdContext owner, Guid? parentId, CancellationToken ct)
    {
        if (parentId is not { } id || id == Guid.Empty) return null;
        return await Mine(owner).AnyAsync(p => p.Id == id && p.ArchivedAt == null, ct)
            ? id : throw new ArgumentException("Page parente introuvable ou archivée.");
    }

    /// <summary>The page first, then its subpages, each after its parent; empty when the page is not the caller's.</summary>
    private async Task<List<NotePage>> SubTreeAsync(HouseholdContext owner, Guid id, CancellationToken ct)
    {
        var parents = await Mine(owner).Select(p => new { p.Id, p.ParentId }).ToListAsync(ct);
        if (parents.All(p => p.Id != id)) return [];
        var children = parents.ToLookup(p => p.ParentId, p => p.Id);
        var ids = new List<Guid> { id };
        for (var i = 0; i < ids.Count; i++) ids.AddRange(children[ids[i]].Where(child => !ids.Contains(child)));
        var pages = await Mine(owner).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        return ids.Where(pages.ContainsKey).Select(found => pages[found]).ToList();
    }

    /// <summary>Saves a written page with its links, then refreshes the pages waiting for its title or citing it.</summary>
    private async Task SaveTextAsync(NotePage page, bool titleChanged, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LinkAsync(page, ct);
        await SaveAsync(ct);
        if (titleChanged && page.Title.Length > 0)
        {
            var key = WikiLinks.KeyOf(page.Title);
            var waiting = await db.NoteLinks.Where(l => l.OwnerUserId == page.OwnerUserId && ((l.TargetId == null && l.TitleKey == key) || l.TargetId == page.Id) && l.SourceId != page.Id)
                .Select(l => l.SourceId).Distinct().ToListAsync(ct);
            if (waiting.Count > 0)
            {
                foreach (var source in await db.NotePages.Where(p => p.OwnerUserId == page.OwnerUserId && waiting.Contains(p.Id)).ToListAsync(ct))
                    await LinkAsync(source, ct);
                await SaveAsync(ct);
            }
        }
        await transaction.CommitAsync(ct);
    }

    /// <summary>
    /// Points each link of the page to its target: a known id stays, written with the target's current title; a title becomes a link when exactly one active page of the
    /// account carries it; anything else is a page to create. Then replaces the page's rows in the links table.
    /// </summary>
    private async Task LinkAsync(NotePage page, CancellationToken ct)
    {
        var old = await db.NoteLinks.Where(l => l.SourceId == page.Id).OrderBy(l => l.Position).ToListAsync(ct);
        var links = WikiLinks.Read(page.Content);
        if (links.Count > 0)
        {
            var titles = await db.NotePages.AsNoTracking().Where(p => p.OwnerUserId == page.OwnerUserId && p.Id != page.Id)
                .Select(p => new { p.Id, p.Title, p.ArchivedAt }).ToListAsync(ct);
            titles.Add(new { page.Id, page.Title, page.ArchivedAt });
            var known = titles.ToDictionary(p => p.Id, p => p.Title);
            var byTitle = titles.Where(p => p.ArchivedAt == null && p.Title.Length > 0).ToLookup(p => WikiLinks.KeyOf(p.Title), p => p.Id);
            page.Relink(WikiLinks.Rewrite(page.Content, link =>
            {
                if (link.PageId is { } id && known.TryGetValue(id, out var title)) return title.Length == 0 ? link : new WikiLink(id, title);
                var same = byTitle[link.Key].Take(2).ToList();
                return same.Count == 1 ? new WikiLink(same[0], known[same[0]]) : new WikiLink(null, link.Title);
            }));
            links = WikiLinks.Read(page.Content);
        }
        if (old.Select(l => (l.TargetId, l.TitleKey)).SequenceEqual(links.Select(l => (l.PageId, l.Key)))) return;
        db.NoteLinks.RemoveRange(old);
        db.NoteLinks.AddRange(links.Select((link, position) => NoteLink.Create(page, position, link)));
    }

    /// <summary>The project belongs to the Tasks module: only the foreign key knows whether it is one of the household's.</summary>
    private async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new DbUpdateConcurrencyException(Changed); }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException { SqlState: "23503", ConstraintName: NotesForeignKeys.Project })
        { throw new ArgumentException("Projet introuvable dans ton foyer."); }
    }

    private async Task<NoteDto> DetailAsync(NotePage page, CancellationToken ct)
    {
        var mine = db.NotePages.AsNoTracking().Where(p => p.HouseholdId == page.HouseholdId && p.OwnerUserId == page.OwnerUserId);
        var parents = await mine.Select(p => new { p.Id, p.ParentId }).ToDictionaryAsync(p => p.Id, p => p.ParentId, ct);
        var ancestors = new List<Guid>();
        for (var parent = page.ParentId; parent is { } id && !ancestors.Contains(id); parent = parents.GetValueOrDefault(id)) ancestors.Insert(0, id);
        var children = parents.Where(p => p.Value == page.Id).Select(p => p.Key).ToList();
        var targets = WikiLinks.Read(page.Content).Where(l => l.PageId is not null).Select(l => l.PageId!.Value).Distinct().ToList();
        var wanted = ancestors.Concat(children).Concat(targets).ToList();
        var refs = (await mine.Where(p => wanted.Contains(p.Id))
                .Select(p => new { p.Id, p.Title, Start = p.Content.Substring(0, 600), p.Icon, p.ArchivedAt }).ToListAsync(ct))
            .ToDictionary(p => p.Id, p => new NoteRefDto(p.Id, NoteText.NameOf(p.Title, p.Start), p.Icon, p.ArchivedAt != null));

        var sources = await db.NoteLinks.Where(l => l.OwnerUserId == page.OwnerUserId && l.TargetId == page.Id && l.SourceId != page.Id)
            .Select(l => l.SourceId).Distinct().ToListAsync(ct);
        var backlinks = (await mine.Where(p => sources.Contains(p.Id) && p.ArchivedAt == null).ToListAsync(ct))
            .Select(p => new NoteBacklinkDto(p.Id, NoteText.NameOf(p.Title, p.Content), p.Icon,
                p.Content.Split('\n').Where(line => line.Contains(page.Id.ToString(), StringComparison.OrdinalIgnoreCase)).Select(NoteText.Line).FirstOrDefault()))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        var attached = (await db.NoteFiles.AsNoTracking().Where(f => f.PageId == page.Id && f.OwnerUserId == page.OwnerUserId)
            .OrderBy(f => f.CreatedAt).ToListAsync(ct)).Select(NoteFileDto.From).ToList();
        return new NoteDto(page.Id, page.ParentId, page.Title, NoteText.NameOf(page.Title, page.Content), page.Content, page.Icon, page.Tags,
            page.IsFavorite, page.IsInbox, page.ArchivedAt, page.ProjectId, page.WantsLinkTitle, page.Version, page.CreatedAt, page.UpdatedAt,
            Refs(ancestors), Refs(children).Where(c => c.IsArchived == page.IsArchived).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
            backlinks, Refs(targets), attached);

        List<NoteRefDto> Refs(IEnumerable<Guid> ids) => ids.Where(refs.ContainsKey).Select(id => refs[id]).ToList();
    }

    private static bool HasTag(IEnumerable<string> tags, string? tag) =>
        string.IsNullOrWhiteSpace(tag) || tags.Contains(tag.Trim().TrimStart('#'), StringComparer.OrdinalIgnoreCase);
}
