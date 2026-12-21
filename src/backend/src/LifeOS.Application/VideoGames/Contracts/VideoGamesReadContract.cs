using LifeOS.Domain.VideoGames;

namespace LifeOS.Application.VideoGames.Contracts;

/// <summary>Reads the Video games read contract needs; implemented by Infrastructure on the video games tables.</summary>
public interface IVideoGamesReadData
{
    /// <summary>Every game of the household with its ratings.</summary>
    Task<IReadOnlyList<VideoGame>> GamesAsync(Guid householdId, CancellationToken ct);
}

public sealed record VideoGameProfileRatingDto(Guid MemberProfileId, int Rating);

/// <summary>A game of the library to play or being played, for the planner: where, with how many, from what age, and what each
/// profile thinks of it.</summary>
public sealed record VideoGameToPlayDto(Guid GameId, string Title, bool Playing, List<string> Platforms, int? MinPlayers, int? MaxPlayers,
    List<string> Modes, int? Pegi, decimal? Mean, List<VideoGameProfileRatingDto> Ratings);

/// <summary>
/// Published read contract of the Video games module (ADR 0009, ADR 0042), for the future planner and the notifications: the
/// pending suggestions and the games to play or being played with players, modes, PEGI and the household's ratings.
/// </summary>
public sealed class VideoGamesReadContract(IVideoGamesReadData data)
{
    /// <summary>How many games Claude suggested wait for the household.</summary>
    public async Task<int> SuggestionCountAsync(Guid householdId, CancellationToken ct) =>
        (await data.GamesAsync(householdId, ct)).Count(g => g.State == "suggested");

    /// <summary>Games being played first, then those to play, by title.</summary>
    public async Task<IReadOnlyList<VideoGameToPlayDto>> GamesToPlayAsync(Guid householdId, CancellationToken ct) =>
        (await data.GamesAsync(householdId, ct))
            .Where(g => g.State is "playing" or "toplay")
            .OrderBy(g => g.State == "toplay").ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new VideoGameToPlayDto(g.Id, g.Title, g.State == "playing", g.PlatformCodes.ToList(), g.MinPlayers, g.MaxPlayers,
                g.ModeCodes.ToList(), g.Pegi, g.Mean,
                g.Ratings.Where(r => r.Rating is not null).Select(r => new VideoGameProfileRatingDto(r.MemberProfileId, r.Rating!.Value)).ToList()))
            .ToList();
}
