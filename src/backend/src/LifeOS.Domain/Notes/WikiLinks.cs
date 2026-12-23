using System.Text;
using System.Text.RegularExpressions;

namespace LifeOS.Domain.Notes;

/// <summary>A link written in a note: <c>[[id|Title]]</c> once it points to a page, <c>[[Title]]</c> while the page is to create.</summary>
public readonly record struct WikiLink(Guid? PageId, string Title)
{
    public string Key => WikiLinks.KeyOf(Title);
}

/// <summary>
/// The links between notes (ADR 0046). The stored text holds the target's id, so renaming a page breaks nothing. Links
/// inside code (fenced blocks and inline code) are plain text: <c>[[ -f x ]]</c> is a shell test, not a page.
/// </summary>
public static partial class WikiLinks
{
    public const int MaxTitleLength = 250;

    [GeneratedRegex(@"\[\[(?:(?<id>[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12})\|)?(?<title>[^\[\]\|\n]{1,250})\]\]")]
    private static partial Regex Token();

    [GeneratedRegex(@"^ {0,3}(?<fence>`{3,}|~{3,})(?<rest>.*)$")]
    private static partial Regex Fence();

    [GeneratedRegex(@"(?<!`)(?<ticks>`+)(?!`).*?(?<!`)\k<ticks>(?!`)")]
    private static partial Regex InlineCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// <summary>How two titles are compared: case, repeated spaces and the shape of the apostrophe never matter; accents and signs do.</summary>
    public static string KeyOf(string title)
    {
        var key = Spaces().Replace(title.Normalize(NormalizationForm.FormC).Replace('’', '\''), " ").Trim().ToLowerInvariant();
        return key.Length <= MaxTitleLength ? key : key[..MaxTitleLength];
    }

    public static List<WikiLink> Read(string content)
    {
        var links = new List<WikiLink>();
        Rewrite(content, link => { links.Add(link); return link; });
        return links;
    }

    /// <summary>The text with every link outside code replaced by <paramref name="change"/>'s answer.</summary>
    public static string Rewrite(string content, Func<WikiLink, WikiLink> change)
    {
        if (!content.Contains("[[", StringComparison.Ordinal)) return content;
        var lines = content.Split('\n');
        string? fence = null;
        for (var i = 0; i < lines.Length; i++)
        {
            var mark = Fence().Match(lines[i]);
            if (fence is not null)
            {
                if (mark.Success && mark.Groups["fence"].Value.StartsWith(fence, StringComparison.Ordinal) && mark.Groups["rest"].Value.Trim().Length == 0)
                    fence = null;
                continue;
            }
            if (mark.Success) { fence = mark.Groups["fence"].Value; continue; }
            lines[i] = RewriteLine(lines[i], change);
        }
        return string.Join('\n', lines);
    }

    /// <summary>The text as it is read: only the title of each link remains.</summary>
    public static string Plain(string content) => Token().Replace(content, match => match.Groups["title"].Value);

    public static string Write(WikiLink link) => link.PageId is { } id ? $"[[{id}|{Label(link.Title)}]]" : $"[[{link.Title}]]";

    /// <summary>A title inside a link: brackets and bars would close it.</summary>
    private static string Label(string title)
    {
        var label = title.Replace('[', '(').Replace(']', ')').Replace('|', '/').Trim();
        return label.Length == 0 ? "Sans titre" : label;
    }

    private static string RewriteLine(string line, Func<WikiLink, WikiLink> change)
    {
        if (!line.Contains("[[", StringComparison.Ordinal)) return line;
        var code = InlineCode().Matches(line);
        return Token().Replace(line, match =>
        {
            if (code.Any(c => match.Index >= c.Index && match.Index < c.Index + c.Length)) return match.Value;
            var title = match.Groups["title"].Value;
            if (title.Trim().Length == 0) return match.Value;
            var link = new WikiLink(match.Groups["id"].Success ? Guid.Parse(match.Groups["id"].Value) : null, title);
            var changed = change(link);
            return changed == link ? match.Value : Write(changed);
        });
    }
}
