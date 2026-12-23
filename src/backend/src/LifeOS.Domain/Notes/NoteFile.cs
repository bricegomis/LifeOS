using System.Text.RegularExpressions;

namespace LifeOS.Domain.Notes;

/// <summary>
/// A picture or a PDF attached to a note (ADR 0046). The text shows it where <c>![name](files/id)</c> or <c>[name](files/id)</c> is
/// written; a file whose line was removed stays listed on the page until it is deleted.
/// </summary>
public sealed partial class NoteFile
{
    public const int MaxNameLength = 200;
    public const int MaxPerPage = 100;

    public Guid Id { get; private set; }
    public Guid PageId { get; private set; }
    public Guid OwnerUserId { get; private set; }
    /// <summary>The name the user knows, shown and offered at download.</summary>
    public string Name { get; private set; } = "";
    /// <summary>The name on the volume, chosen by the server.</summary>
    public string FileName { get; private set; } = "";
    public string ContentType { get; private set; } = "";
    public long Size { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private NoteFile() { }

    public static NoteFile Create(NotePage page, string? name, string fileName, string contentType, long size, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), PageId = page.Id, OwnerUserId = page.OwnerUserId, Name = Clean(name), FileName = fileName, ContentType = contentType, Size = size, CreatedAt = now,
    };

    /// <summary>Follows its line to another page of the account, when its own page is deleted.</summary>
    public void MoveTo(NotePage page)
    {
        if (page.OwnerUserId != OwnerUserId) throw new ArgumentException("Page d'un autre compte.");
        PageId = page.Id;
    }

    /// <summary>What the text writes to show this file.</summary>
    public string Path => $"files/{Id}";

    /// <summary>The text without the ids of its files, which nobody searches.</summary>
    public static string WithoutPaths(string content) => PathInText().Replace(content, "]");

    [GeneratedRegex(@"\]\(files/[0-9a-f-]{36}\)", RegexOptions.IgnoreCase)]
    private static partial Regex PathInText();

    private static string Clean(string? name)
    {
        var last = (name ?? "").Split('/', '\\').Last();
        var clean = new string(last.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length == 0) return "Fichier";
        return clean.Length <= MaxNameLength ? clean : clean[..MaxNameLength].TrimEnd();
    }
}
