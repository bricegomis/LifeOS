using System.Text.Json;

namespace LifeOS.Api.Screen;

public sealed record ScreenRatingsBriefDto(int? TmdbId, decimal? Tmdb);

/// <summary>
/// What a write tool answers by default: the title in a few fields, without seasons, episodes, viewings nor profiles.
/// </summary>
/// <param name="Changed">The fields of the full sheet that the call changed (<c>created</c> for a new title).</param>
public sealed record ScreenTitleBriefDto(
    Guid Id,
    string Kind,
    string Title,
    int? Year,
    string State,
    string? Production,
    bool SummaryFromTmdb,
    bool HasSummary,
    ScreenRatingsBriefDto PublicRatings,
    int EpisodesTotal,
    int EpisodesSeen,
    List<string> Changed)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static ScreenTitleBriefDto From(ScreenTitleDto t, List<string> changed) => new(t.Id, t.Kind, t.Title, t.Year, t.State,
        t.Production, t.SummaryFromTmdb, !string.IsNullOrWhiteSpace(t.Summary), new ScreenRatingsBriefDto(t.PublicRatings.TmdbId, t.PublicRatings.Tmdb),
        t.EpisodesTotal, t.EpisodesSeen, changed);

    /// <summary>The fields of the sheet (names as in the JSON) that differ between the two readings, its update time aside.</summary>
    public static List<string> Changes(ScreenTitleDto before, ScreenTitleDto after)
    {
        var old = JsonSerializer.SerializeToElement(before, Web);
        return JsonSerializer.SerializeToElement(after, Web).EnumerateObject()
            .Where(p => p.Name != "updatedAt" && !(old.TryGetProperty(p.Name, out var value) && JsonElement.DeepEquals(value, p.Value)))
            .Select(p => p.Name).ToList();
    }
}

/// <summary>A title in a list: enough to choose, filter and walk the library; the rest is in get_screen_title.</summary>
public sealed record ScreenTitleListItemDto(
    Guid Id,
    string Kind,
    string Title,
    int? Year,
    string State,
    List<string> Genres,
    string? Production,
    bool HasSummary,
    bool SummaryFromTmdb,
    int? TmdbId,
    int EpisodesSeen,
    int EpisodesTotal)
{
    public static ScreenTitleListItemDto From(ScreenTitleDto t) => new(t.Id, t.Kind, t.Title, t.Year, t.State, t.Genres, t.Production,
        !string.IsNullOrWhiteSpace(t.Summary), t.SummaryFromTmdb, t.PublicRatings.TmdbId, t.EpisodesSeen, t.EpisodesTotal);
}

/// <summary>One title of a batch refresh of the public ratings and TMDB's summary.</summary>
/// <param name="Status">ok, skipped (nothing asked, see <paramref name="Message"/>), error or notfound.</param>
/// <param name="SummaryUpdated">The summary changed (TMDB's French synopsis found or replaced).</param>
/// <param name="TmdbIdUsed">The TMDB id the title is matched with after the call.</param>
public sealed record ScreenRefreshResultDto(Guid Id, string? Title, string Status, string? Message, bool SummaryUpdated, int? TmdbIdUsed);
