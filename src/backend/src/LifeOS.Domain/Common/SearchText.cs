using System.Globalization;
using System.Text;

namespace LifeOS.Domain.Common;

/// <summary>Text searches of the lists: case, accents, apostrophes and punctuation never matter.</summary>
public static class SearchText
{
    /// <summary>Lower case, without accents, everything but letters and digits as spaces: « L'Été » gives « l ete ».</summary>
    public static string Normalize(string text) => Plain(text, keepGaps: true);

    /// <summary>Same, without any space, to compare whole names: « L'Été » gives « lete ».</summary>
    public static string Compact(string text) => Plain(text, keepGaps: false);

    /// <summary>Every word of <paramref name="query"/> is found somewhere in <paramref name="texts"/>; an empty query matches everything.</summary>
    public static bool Matches(string? query, params IEnumerable<string?> texts)
    {
        var words = Normalize(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length == 0 || words.All(Normalize(string.Join(' ', texts)).Contains);
    }

    private static string Plain(string text, bool keepGaps)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
            else if (keepGaps) builder.Append(' ');
        }
        return builder.ToString();
    }
}
