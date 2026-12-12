namespace LifeOS.Application.Screen;

/// <summary>What to look up: the title as the user typed it, its year and type, and the ids already known.</summary>
public sealed record PublicRatingsQuery(string Kind, string Title, int? Year, int? TmdbId, string? ImdbId);

/// <summary>TMDB's answer: null ids and rating when it found nothing.</summary>
/// <param name="PosterUrl">The poster TMDB knows, used when the title has none.</param>
/// <param name="Overview">TMDB's synopsis in French, null when TMDB has none in French.</param>
public sealed record TmdbAnswer(int? TmdbId, string? ImdbId, decimal? Rating, int? Votes, string? PosterUrl, string? Overview = null);

/// <summary>OMDb's answer (IMDb, Rotten Tomatoes on 100, Metacritic on 100): all null when it found nothing.</summary>
public sealed record OmdbAnswer(string? ImdbId, decimal? Imdb, int? ImdbVotes, int? RottenTomatoes, int? Metacritic);

/// <summary>
/// The answer of the rating sites (ADR 0027). A site not configured, down or refusing the key gives a null answer, and
/// the other site still answers; <paramref name="Complete"/> is true when every configured site answered.
/// </summary>
public sealed record PublicRatingsResult(TmdbAnswer? Tmdb, OmdbAnswer? Omdb, bool Complete);

/// <summary>
/// Public ratings of films and series from rating sites (ADR 0027): TMDB first (French titles, its id, the IMDb id and a
/// poster), OMDb next (IMDb, Rotten Tomatoes, Metacritic), asked with the IMDb id when TMDB gave one, else with the title.
/// </summary>
public interface IPublicRatingsSource
{
    /// <summary>False when no site is configured: nothing is looked up.</summary>
    bool Enabled { get; }

    Task<PublicRatingsResult> LookupAsync(PublicRatingsQuery query, CancellationToken ct);
}
