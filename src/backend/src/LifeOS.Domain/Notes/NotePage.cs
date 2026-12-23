using LifeOS.Domain.Common;

namespace LifeOS.Domain.Notes;

/// <summary>
/// A note (ADR 0046): a title, raw Markdown, an optional emoji, tags and an optional parent page of the same owner (a tree of
/// any depth, never a cycle). Private to its account. « À trier » is a state, left when the page is moved somewhere. The
/// version counts the changes of its text (title, content, icon, tags) so that two devices never overwrite each other.
/// </summary>
public sealed class NotePage : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxContentLength = 200_000;
    public const int MaxIconLength = 32;
    public const int MaxTags = 20;
    public const int MaxTagLength = 50;

    public Guid HouseholdId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid? ParentId { get; private set; }
    /// <summary>Empty when the note has none: lists then show its first line.</summary>
    public string Title { get; private set; } = "";
    public string Content { get; private set; } = "";
    public string? Icon { get; private set; }
    public List<string> Tags { get; private set; } = [];
    public bool IsFavorite { get; private set; }
    public bool IsInbox { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }
    /// <summary>A project of the household, held by the Tasks module: only its id is known here.</summary>
    public Guid? ProjectId { get; private set; }
    /// <summary>The note is a lone link whose page title is still to read.</summary>
    public bool WantsLinkTitle { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    /// <summary>Title, tags and content without case nor accents (<see cref="SearchText"/>), searched by the database.</summary>
    public string Search { get; private set; } = "";
    public bool IsArchived => ArchivedAt is not null;

    private NotePage() { }

    /// <param name="id">Given by the device that wrote the note offline, so that sending it twice creates it once.</param>
    public static NotePage Create(Guid? id, Guid householdId, Guid ownerUserId, string? title, string? content, string? icon,
        IEnumerable<string>? tags, bool inbox, DateTimeOffset now)
    {
        if (householdId == Guid.Empty || ownerUserId == Guid.Empty) throw new ArgumentException("Compte obligatoire.");
        var page = new NotePage
        {
            Id = id is { } given && given != Guid.Empty ? given : Guid.NewGuid(),
            HouseholdId = householdId, OwnerUserId = ownerUserId, IsInbox = inbox, CreatedAt = now,
        };
        page.Write(title, content, icon, tags, now);
        page.WantsLinkTitle = page.Title.Length == 0 && page.LoneLink is not null;
        return page;
    }

    /// <summary>The address when the whole content is one web link, else null.</summary>
    public Uri? LoneLink
    {
        get
        {
            var text = Content.Trim();
            return text.Length is > 0 and <= 2000 && !text.Any(char.IsWhiteSpace)
                && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
        }
    }

    /// <summary>Replaces the text; the version moves only when something really changed.</summary>
    public bool Write(string? title, string? content, string? icon, IEnumerable<string>? tags, DateTimeOffset now)
    {
        var newTitle = CleanTitle(title);
        var newContent = (content ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace("\0", "");
        if (newContent.Length > MaxContentLength) throw new ArgumentException($"Une note fait au plus {MaxContentLength / 1000} 000 caractères.");
        var newIcon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
        if (newIcon?.Length > MaxIconLength) throw new ArgumentException("L'icône est un seul emoji.");
        var newTags = CleanTags(tags);
        if (Version > 0 && newTitle == Title && newContent == Content && newIcon == Icon && newTags.SequenceEqual(Tags)) return false;
        (Title, Content, Icon, Tags) = (newTitle, newContent, newIcon, newTags);
        if (Title.Length > 0) WantsLinkTitle = false;
        Version++;
        Touch(now);
        return true;
    }

    /// <summary>Same text with its links pointing elsewhere (a page created, deleted): neither a new version nor a new date.</summary>
    public void Relink(string content)
    {
        Content = content;
        Index();
    }

    /// <summary>
    /// The title read on the linked page. The version moves: a device editing the note merges it, it does not erase it.
    /// Without a title, the address stays the name of the note.
    /// </summary>
    public void SetLinkTitle(string? title, DateTimeOffset now)
    {
        if (!WantsLinkTitle) return;
        WantsLinkTitle = false;
        if (Title.Length > 0 || string.IsNullOrWhiteSpace(title)) return;
        var clean = string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Title = clean.Length <= MaxTitleLength ? clean : clean[..(MaxTitleLength - 1)].TrimEnd() + "…";
        Version++;
        Touch(now);
    }

    /// <summary>
    /// Moves the page under <paramref name="parentId"/> (an active page of the same owner, checked by the caller), or to the
    /// first level; its subpages follow, and it leaves « À trier ». The new parent is never the page nor one of its subpages.
    /// </summary>
    public void MoveUnder(Guid? parentId, Func<Guid, Guid?> parentOf)
    {
        var id = parentId == Guid.Empty ? null : parentId;
        for (var cursor = id; cursor is { } current; cursor = parentOf(current))
            if (current == Id) throw new ArgumentException("Une page ne peut pas être rangée dans elle-même ni dans une de ses sous-pages.");
        ParentId = id;
        IsInbox = false;
    }

    public void SetFavorite(bool favorite) => IsFavorite = favorite;

    /// <summary>Attaches the page to a project of its household (checked by the foreign key), or detaches it.</summary>
    public void SetProject(Guid? projectId) => ProjectId = projectId == Guid.Empty ? null : projectId;

    /// <summary>A page and its subpages archived together share the same moment, so they come back together.</summary>
    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    /// <summary>Back to the first level when the parent stays archived.</summary>
    public void Detach() => ParentId = null;

    /// <summary>Same rules as the tags of the todos (ADR 0017), in a list of their own.</summary>
    public static List<string> CleanTags(IEnumerable<string>? tags)
    {
        var clean = (tags ?? []).Select(t => t?.Trim().TrimStart('#').Trim() ?? "").Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean.Count > MaxTags) throw new ArgumentException($"Une note porte au plus {MaxTags} étiquettes.");
        if (clean.Any(t => t.Length > MaxTagLength)) throw new ArgumentException($"Une étiquette fait au plus {MaxTagLength} caractères.");
        return clean;
    }

    private static string CleanTitle(string? title)
    {
        var clean = (title ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace("\0", "").Trim();
        return clean.Length <= MaxTitleLength ? clean : throw new ArgumentException($"Un titre fait au plus {MaxTitleLength} caractères.");
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Index();
    }

    private void Index() => Search = SearchText.Normalize($"{Title}\n{string.Join(' ', Tags)}\n{WikiLinks.Plain(NoteFile.WithoutPaths(Content))}");
}

/// <summary>One link of a page, recomputed at each save: to a page, or to a title that no page has yet.</summary>
public sealed class NoteLink
{
    public Guid SourceId { get; private set; }
    public int Position { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public Guid? TargetId { get; private set; }
    /// <summary><see cref="WikiLinks.KeyOf"/> of the written title.</summary>
    public string TitleKey { get; private set; } = "";

    private NoteLink() { }

    public static NoteLink Create(NotePage source, int position, WikiLink link) =>
        new() { SourceId = source.Id, Position = position, OwnerUserId = source.OwnerUserId, TargetId = link.PageId, TitleKey = link.Key };
}
