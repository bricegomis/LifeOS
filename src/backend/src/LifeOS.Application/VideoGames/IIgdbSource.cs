using LifeOS.Domain.VideoGames;

namespace LifeOS.Application.VideoGames;

/// <summary>What to look up on IGDB: the title as typed, and the IGDB id or page slug when known (a fix by hand).</summary>
public sealed record IgdbQuery(string Title, int? IgdbId, string? Slug = null);

/// <summary>IGDB's answer (<see cref="IgdbFacts.NotFound"/> when it found nothing) and the cover image it knows.</summary>
public sealed record IgdbAnswer(IgdbFacts Facts, string? CoverUrl);

/// <summary>
/// The IGDB data of video games (ADR 0042): players' and press ratings, the card's facts and the cover. Not configured:
/// <see cref="Enabled"/> is false and nothing is asked. A site down or refused credentials throw.
/// </summary>
public interface IIgdbSource
{
    bool Enabled { get; }

    Task<IgdbAnswer> LookupAsync(IgdbQuery query, CancellationToken ct);
}
