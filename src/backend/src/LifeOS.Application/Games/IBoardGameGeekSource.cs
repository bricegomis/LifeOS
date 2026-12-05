using LifeOS.Domain.Games;

namespace LifeOS.Application.Games;

/// <summary>What to look up on BoardGameGeek: the name as the user typed it, whether it is an extension, and the BGG id if known.</summary>
public sealed record BggQuery(string Name, bool IsExtension, int? BggId);

/// <summary>BoardGameGeek's answer (<see cref="BggFacts.NotFound"/> when it found nothing) and the box image it knows.</summary>
public sealed record BggAnswer(BggFacts Facts, string? ImageUrl);

/// <summary>
/// The BoardGameGeek rating of board games (ADR 0029): its users' average, votes and rank, the card's facts and the box image.
/// Not configured: <see cref="Enabled"/> is false and nothing is asked. A site down, a refused token or a queued request throws.
/// </summary>
public interface IBoardGameGeekSource
{
    bool Enabled { get; }

    Task<BggAnswer> LookupAsync(BggQuery query, CancellationToken ct);
}
