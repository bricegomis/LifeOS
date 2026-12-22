using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace LifeOS.Architecture.Tests;

/// <summary>What the user reads says « tu » (ADR 0016), error messages included. The assistant's tools speak to Claude and keep « vous ».</summary>
public sealed partial class UserTextTests
{
    [GeneratedRegex("""(?<![\p{L}-])(?:[Vv]ous|[Vv]otre|[Vv]os|(?!(?:assez|chez|nez)\b)\p{L}{2,}ez)(?!\p{L})""")]
    private static partial Regex Vous();

    [GeneratedRegex("rendez-vous", RegexOptions.IgnoreCase)]
    private static partial Regex Appointment();

    [Fact]
    public void Messages_shown_to_the_user_say_tu()
    {
        var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", "..", "src"));
        var separator = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{separator}obj{separator}") && !path.Contains($"{separator}bin{separator}")
                && !path.Contains($"{separator}Migrations{separator}") && !path.EndsWith("AssistantTools.cs", StringComparison.Ordinal))
            .SelectMany(path => File.ReadLines(path).Select((line, index) => (Path: path, Line: index + 1, Text: Appointment().Replace(line, ""))))
            .Where(l => !l.Text.TrimStart().StartsWith("//", StringComparison.Ordinal) && Vous().IsMatch(l.Text)
                // Answers of refresh_screen_titles_batch, read by Claude.
                && !l.Text.Contains("refresh_screen_title_ratings", StringComparison.Ordinal))
            .Select(l => $"{Path.GetRelativePath(src, l.Path)}:{l.Line}: {l.Text.Trim()}")
            .ToList();
        Assert.Empty(offenders);
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
