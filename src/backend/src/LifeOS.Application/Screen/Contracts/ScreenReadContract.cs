using LifeOS.Domain.Screen;

namespace LifeOS.Application.Screen.Contracts;

/// <summary>Reads the Films and series read contract needs; implemented by Infrastructure on the screen tables.</summary>
public interface IScreenReadData
{
    /// <summary>Every title of the household with its episodes and viewings.</summary>
    Task<IReadOnlyList<ScreenTitle>> TitlesAsync(Guid householdId, CancellationToken ct);

    /// <summary>The household's profiles, the main one first.</summary>
    Task<IReadOnlyList<Guid>> ProfileIdsAsync(Guid householdId, CancellationToken ct);
}

/// <param name="MemberProfileId">The profile following the series.</param>
/// <param name="NextSeason">The next episode to watch; null when every known episode is seen.</param>
public sealed record SeriesInProgressDto(Guid TitleId, Guid MemberProfileId, string Title, int? NextSeason, int? NextEpisode,
    string? NextEpisodeTitle, int EpisodesSeen, int EpisodesTotal, DateOnly StartedOn);

/// <param name="ToWatchBy">The profiles who have not seen it yet (nor abandoned it), the main profile first.</param>
public sealed record FilmToWatchDto(Guid TitleId, string Title, int? Year, int? DurationMinutes, List<string> Genres, List<Guid> ToWatchBy);

/// <param name="Kind">viewing (a film or a series seen to the end, or abandoned) or episode.</param>
/// <param name="MemberProfileId">Who saw it: a viewing seen together gives one line per profile, with their rating.</param>
/// <param name="Outcome">watched or abandoned for a viewing; watched for an episode.</param>
public sealed record ScreenSeenDto(DateOnly Date, Guid MemberProfileId, Guid TitleId, string Title, string Kind, string Outcome,
    int? Season, int? Episode, int? Rating);

/// <summary>
/// Published read contract of the Films and series module (ADR 0009, ADR 0025), for the future planner: series in
/// progress with their next episode, films to watch with their duration and who has not seen them, and what was seen per
/// day and per profile.
/// </summary>
public sealed class ScreenReadContract(IScreenReadData data, TimeProvider clock)
{
    private const int MaxDays = 366;

    public DateOnly Today() => ScreenClock.Today(clock);

    /// <summary>How many titles Claude suggested wait for the household (state « suggested » of the main profile), for « À traiter » (ADR 0034).</summary>
    public async Task<int> SuggestionCountAsync(Guid householdId, CancellationToken ct)
    {
        var main = (await data.ProfileIdsAsync(householdId, ct)).FirstOrDefault();
        return main == Guid.Empty ? 0 : (await data.TitlesAsync(householdId, ct)).Count(t => t.StateFor(main) == "suggested");
    }

    /// <summary>Series with a viewing in progress, the oldest started first.</summary>
    public async Task<IReadOnlyList<SeriesInProgressDto>> SeriesInProgressAsync(Guid householdId, CancellationToken ct) =>
        (await data.TitlesAsync(householdId, ct))
            .Where(t => t.IsSeries && t.CurrentViewing?.StartedOn is not null)
            .Select(t =>
            {
                var next = t.NextEpisode;
                var viewing = t.CurrentViewing!;
                return new SeriesInProgressDto(t.Id, viewing.Viewers.Select(v => v.MemberProfileId).FirstOrDefault(), t.Title, next?.Season, next?.Number, next?.Title,
                    t.Episodes.Count(e => viewing.HasTick(e.Id)), t.Episodes.Count, viewing.StartedOn!.Value);
            })
            .OrderBy(s => s.StartedOn).ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>
    /// Films « À voir » for at least one profile (neither suggested nor « pas pour moi »), with the profiles who have not
    /// seen them, by title.
    /// </summary>
    public async Task<IReadOnlyList<FilmToWatchDto>> FilmsToWatchAsync(Guid householdId, CancellationToken ct)
    {
        var profiles = await data.ProfileIdsAsync(householdId, ct);
        return (await data.TitlesAsync(householdId, ct))
            .Where(t => !t.IsSeries)
            .Select(t => new FilmToWatchDto(t.Id, t.Title, t.Year, t.DurationMinutes, t.Genres.ToList(),
                profiles.Where(p => t.StateFor(p) == "towatch").ToList()))
            .Where(f => f.ToWatchBy.Count > 0)
            .OrderBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Viewings ended and episodes seen from <paramref name="from"/> to <paramref name="to"/> included (366 days at most);
    /// ticks without a day are left out.
    /// </summary>
    public async Task<IReadOnlyList<ScreenSeenDto>> SeenAsync(Guid householdId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from) throw new ArgumentException("La fin de la période vient après son début.");
        if (to.DayNumber - from.DayNumber >= MaxDays) throw new ArgumentException($"Une période fait au plus {MaxDays} jours.");
        bool Within(DateOnly? day) => day is { } d && d >= from && d <= to;
        return (await data.TitlesAsync(householdId, ct))
            .SelectMany(t =>
            {
                var episodes = t.Episodes.ToDictionary(e => e.Id);
                var viewings = t.Viewings
                    .Where(v => v.Outcome != "watching" && Within(v.FinishedOn))
                    .SelectMany(v => v.Viewers.Select(p =>
                        new ScreenSeenDto(v.FinishedOn!.Value, p.MemberProfileId, t.Id, t.Title, "viewing", v.Outcome, null, null, p.Rating)));
                var ticks = t.Viewings
                    .SelectMany(v => v.Viewers.Take(1).SelectMany(p => v.Ticks.Select(k => (Profile: p.MemberProfileId, Tick: k))))
                    .Where(x => Within(x.Tick.WatchedOn) && episodes.ContainsKey(x.Tick.EpisodeId))
                    .Select(x => new ScreenSeenDto(x.Tick.WatchedOn!.Value, x.Profile, t.Id, t.Title, "episode", "watched",
                        episodes[x.Tick.EpisodeId].Season, episodes[x.Tick.EpisodeId].Number, null));
                return viewings.Concat(ticks);
            })
            .OrderBy(s => s.Date).ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Season).ThenBy(s => s.Episode)
            .ToList();
    }
}
