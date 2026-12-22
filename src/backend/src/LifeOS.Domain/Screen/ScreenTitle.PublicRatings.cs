using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>What TMDB and OMDb say of the title (ADR 0027).</summary>
public sealed partial class ScreenTitle
{
    // Public ratings (ADR 0027)

    /// <summary>
    /// Keeps what TMDB answered: its id, the IMDb id it knows and its users' rating (null = no match or no votes yet).
    /// The user's own data is never touched.
    /// </summary>
    public void ApplyTmdb(int? tmdbId, string? imdbId, decimal? rating, int? votes)
    {
        if (tmdbId is < 1) throw new ArgumentException("Identifiant TMDB invalide.");
        if (rating is < 0 or > 10) throw new ArgumentException("Une note TMDB va de 0 à 10.");
        if (votes is < 0) throw new ArgumentException("Un nombre de votes est positif.");
        TmdbId = tmdbId;
        if (CleanImdbId(imdbId) is { } imdb) ImdbId = imdb;
        TmdbRating = rating is { } r ? Math.Round(r, 1) : null;
        TmdbVotes = votes;
    }

    /// <summary>Keeps what OMDb answered: IMDb rating and votes, Rotten Tomatoes and Metacritic (null = not given).</summary>
    public void ApplyOmdb(string? imdbId, decimal? imdb, int? imdbVotes, int? rottenTomatoes, int? metacritic)
    {
        if (imdb is < 0 or > 10) throw new ArgumentException("Une note IMDb va de 0 à 10.");
        if (imdbVotes is < 0) throw new ArgumentException("Un nombre de votes est positif.");
        if (rottenTomatoes is < 0 or > 100 || metacritic is < 0 or > 100)
            throw new ArgumentException("Une note Rotten Tomatoes ou Metacritic va de 0 à 100.");
        if (CleanImdbId(imdbId) is { } id) ImdbId = id;
        ImdbRating = imdb is { } i ? Math.Round(i, 1) : null;
        ImdbVotes = imdbVotes;
        RottenTomatoes = rottenTomatoes;
        Metacritic = metacritic;
    }

    /// <summary>
    /// Keeps TMDB's French synopsis when the title has no summary or only TMDB's; a summary written by hand stays.
    /// </summary>
    public void ApplyTmdbSummary(string? overview)
    {
        if (Summary is not null && !SummaryFromTmdb) return;
        var text = string.IsNullOrWhiteSpace(overview) ? null : overview.Trim();
        if (text is { Length: > MaxSummaryLength }) text = text[..MaxSummaryLength];
        Summary = text;
        SummaryFromTmdb = text is not null;
    }

    /// <summary>A summary written by the user or the assistant (null or blank removes it; TMDB may then fill it again).</summary>
    public void SetSummary(string? summary, DateTimeOffset now)
    {
        var text = Clean(summary, MaxSummaryLength, "Résumé");
        if (text == Summary) return;
        Summary = text;
        SummaryFromTmdb = false;
        UpdatedAt = now;
    }

    /// <summary>Every rating site configured answered: the title is next looked up when its ratings are refreshed.</summary>
    public void MarkRatingsChecked(DateTimeOffset now) => RatingsCheckedAt = now;

    private static string? CleanImdbId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var clean = id.Trim();
        return IsImdbId(clean) ? clean : throw new ArgumentException("Identifiant IMDb invalide (tt suivi de chiffres).");
    }

    /// <summary>Fixes a wrong match by hand: the title is looked up again on TMDB with this id.</summary>
    public void MatchTmdb(int tmdbId)
    {
        if (tmdbId < 1) throw new ArgumentException("Identifiant TMDB invalide.");
        if (TmdbId == tmdbId) { RatingsCheckedAt = null; return; }
        ForgetMatch();
        TmdbId = tmdbId;
    }

    /// <summary>The match no longer holds (title or year changed, new match): ids forgotten, to look up again.</summary>
    private void ForgetMatch()
    {
        TmdbId = null;
        ImdbId = null;
        RatingsCheckedAt = null;
        if (SummaryFromTmdb) { Summary = null; SummaryFromTmdb = false; }
    }

    public static bool IsImdbId(string id) =>
        id.Length is >= 3 and <= 20 && id.StartsWith("tt", StringComparison.Ordinal) && id[2..].All(char.IsAsciiDigit);
}
