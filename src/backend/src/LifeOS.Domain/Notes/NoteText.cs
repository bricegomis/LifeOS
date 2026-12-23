using System.Text.RegularExpressions;
using LifeOS.Domain.Common;

namespace LifeOS.Domain.Notes;

/// <summary>Short plain texts read from a note's Markdown, for lists and search results (ADR 0046).</summary>
public static partial class NoteText
{
    public const int MaxExcerptLength = 140;

    [GeneratedRegex(@"^\s*(?:(?:#{1,6}|>|[-*+]|\d+[.)])\s+)*(?:\[[ xX]\]\s+)?")]
    private static partial Regex Marker();

    [GeneratedRegex(@"!?\[(?<text>[^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"</?(?:details|summary)\b[^>]*>|\*\*|__|~~|`+", RegexOptions.IgnoreCase)]
    private static partial Regex Mark();

    [GeneratedRegex(@"^[\s|:*_=~`-]*$")]
    private static partial Regex Empty();

    /// <summary>A line without its Markdown signs, cut to a readable length; empty for a rule or a table separator.</summary>
    public static string Line(string line)
    {
        if (Empty().IsMatch(line)) return "";
        var text = Mark().Replace(Link().Replace(WikiLinks.Plain(Marker().Replace(line, "")), "${text}"), "").Replace('|', ' ').Trim();
        return text.Length <= MaxExcerptLength ? text : text[..(MaxExcerptLength - 1)].TrimEnd() + "…";
    }

    /// <summary>What a list calls the note: its title, else its first line, else « Sans titre ».</summary>
    public static string NameOf(string title, string content) =>
        title.Length > 0 ? title : Lines(content).FirstOrDefault() ?? "Sans titre";

    /// <summary>The first line under the name of the note.</summary>
    public static string? Excerpt(string title, string content) => Lines(content).Skip(title.Length > 0 ? 0 : 1).FirstOrDefault();

    /// <summary>The first line holding one of the searched words, else the beginning of the note.</summary>
    public static string? Around(string title, string content, IReadOnlyCollection<string> words) =>
        Lines(content).FirstOrDefault(line => words.Any(SearchText.Normalize(line).Contains)) ?? Excerpt(title, content);

    private static IEnumerable<string> Lines(string content) => content.Split('\n').Select(Line).Where(line => line.Length > 0);
}
