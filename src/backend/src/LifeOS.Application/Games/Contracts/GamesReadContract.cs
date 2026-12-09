using LifeOS.Domain.Games;

namespace LifeOS.Application.Games.Contracts;

/// <summary>Reads the Board games read contract needs; implemented by Infrastructure on the games tables.</summary>
public interface IGamesReadData
{
    /// <summary>Every game of the household with its ratings.</summary>
    Task<IReadOnlyList<BoardGame>> GamesAsync(Guid householdId, CancellationToken ct);
}

public sealed record GameProfileRatingDto(Guid MemberProfileId, int Rating);

/// <summary>A game at home, for the planner: who can play it, how long, from what age, and what each profile thinks of it.</summary>
public sealed record GameAtHomeDto(Guid GameId, string Name, Guid? BaseGameId, int? MinPlayers, int? MaxPlayers, int? MinMinutes,
    int? MaxMinutes, int? MinAge, List<string> Categories, decimal? Mean, List<GameProfileRatingDto> Ratings);

/// <summary>
/// Published read contract of the Board games module (ADR 0009, ADR 0029), for the future planner: the games at home with
/// players, duration, age and the household's ratings.
/// </summary>
public sealed class GamesReadContract(IGamesReadData data)
{
    /// <summary>How many games Claude suggested wait for the household, for « À traiter » (ADR 0034).</summary>
    public async Task<int> SuggestionCountAsync(Guid householdId, CancellationToken ct) =>
        (await data.GamesAsync(householdId, ct)).Count(g => g.State == "suggested");

    /// <summary>Games and extensions at home, base games first, by name.</summary>
    public async Task<IReadOnlyList<GameAtHomeDto>> GamesAtHomeAsync(Guid householdId, CancellationToken ct) =>
        (await data.GamesAsync(householdId, ct))
            .Where(g => g.State == "home")
            .OrderBy(g => g.IsExtension).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new GameAtHomeDto(g.Id, g.Name, g.BaseGameId, g.MinPlayers, g.MaxPlayers, g.MinMinutes, g.MaxMinutes, g.MinAge,
                g.Categories.ToList(), g.Mean,
                g.Ratings.Where(r => r.Rating is not null).Select(r => new GameProfileRatingDto(r.MemberProfileId, r.Rating!.Value)).ToList()))
            .ToList();
}
