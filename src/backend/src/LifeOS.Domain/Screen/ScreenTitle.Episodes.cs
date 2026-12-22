using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>Seasons, episodes and their ticks (ADR 0025).</summary>
public sealed partial class ScreenTitle
{
    // Seasons and episodes

    /// <summary>Adds the next season with <paramref name="episodeCount"/> numbered episodes without titles; returns its number.</summary>
    public int AddSeason(int episodeCount, DateTimeOffset now)
    {
        RequireSeries();
        if (episodeCount is < 1 or > MaxEpisodesPerSeason) throw new ArgumentException($"Une saison a de 1 à {MaxEpisodesPerSeason} épisodes.");
        var number = _episodes.Count == 0 ? 1 : _episodes.Max(e => e.Season) + 1;
        if (number > MaxSeasons) throw new ArgumentException($"Une série a au plus {MaxSeasons} saisons.");
        CheckEpisodeRoom(episodeCount);
        for (var i = 1; i <= episodeCount; i++) _episodes.Add(new ScreenEpisode(Guid.NewGuid(), number, i, null, null));
        UpdatedAt = now;
        return number;
    }

    /// <summary>
    /// Creates or completes episodes of a season (the assistant fills titles and air days): an episode already there by its
    /// number gets the title and day given, the others are added. Episodes not listed stay as they are.
    /// </summary>
    public void UpsertEpisodes(int season, IEnumerable<EpisodeInfo> episodes, DateTimeOffset now)
    {
        RequireSeries();
        if (season is < 1 or > MaxSeasons) throw new ArgumentException($"Numéro de saison : de 1 à {MaxSeasons}.");
        var items = episodes.ToList();
        if (items.Count == 0) throw new ArgumentException("Donne au moins un épisode.");
        if (items.Select(e => e.Number).Distinct().Count() != items.Count) throw new ArgumentException("Un numéro d'épisode figure deux fois.");
        CheckEpisodeRoom(items.Count(i => !_episodes.Any(e => e.Season == season && e.Number == i.Number)));
        foreach (var info in items)
        {
            if (info.Number is < 1 or > MaxEpisodesPerSeason) throw new ArgumentException($"Numéro d'épisode : de 1 à {MaxEpisodesPerSeason}.");
            var existing = _episodes.SingleOrDefault(e => e.Season == season && e.Number == info.Number);
            if (existing is null) _episodes.Add(new ScreenEpisode(Guid.NewGuid(), season, info.Number, info.Title, info.AiredOn));
            else existing.Update(info.Title, info.AiredOn);
        }
        UpdatedAt = now;
    }

    public void UpdateEpisode(Guid episodeId, string? title, DateOnly? airedOn, DateTimeOffset now)
    {
        FindEpisode(episodeId).Update(title, airedOn);
        UpdatedAt = now;
    }

    /// <summary>Removes an episode and its ticks in every viewing.</summary>
    public void RemoveEpisode(Guid episodeId, DateTimeOffset now)
    {
        var episode = FindEpisode(episodeId);
        _episodes.Remove(episode);
        foreach (var viewing in _viewings) viewing.RemoveTick(episode.Id);
        UpdatedAt = now;
    }

    /// <summary>Removes a season: its episodes, their ticks and its ratings in every viewing.</summary>
    public void RemoveSeason(int season, DateTimeOffset now)
    {
        var episodes = _episodes.Where(e => e.Season == season).ToList();
        if (episodes.Count == 0) throw new ArgumentException("Saison introuvable pour cette série.");
        foreach (var episode in episodes)
        {
            _episodes.Remove(episode);
            foreach (var viewing in _viewings) viewing.RemoveTick(episode.Id);
        }
        foreach (var viewing in _viewings) viewing.RateSeason(season, null);
        UpdatedAt = now;
    }

    // Ticks

    /// <summary>
    /// Ticks episodes as seen (on <paramref name="day"/>, today by default). Without a viewing in progress, the first tick
    /// starts one for <paramref name="viewerId"/>, which lifts « pas pour moi » and a pending suggestion; a title already
    /// seen is watched again with <see cref="StartViewing"/>, an abandoned one is resumed with <see cref="Resume"/>.
    /// </summary>
    public void Tick(IEnumerable<Guid> episodeIds, DateOnly? day, Guid viewerId, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        var ids = episodeIds.Distinct().ToList();
        if (ids.Count == 0) throw new ArgumentException("Aucun épisode à cocher.");
        var episodes = ids.Select(FindEpisode).ToList();
        var seen = day ?? today;
        if (seen > today) throw new ArgumentException("Un épisode ne se coche pas dans le futur.");
        var viewing = CurrentViewing;
        if (viewing is null)
        {
            viewing = LastViewing?.Outcome switch
            {
                "watched" => throw new ArgumentException("Ce titre est vu : « Revoir » commence un nouveau visionnage."),
                "abandoned" => throw new ArgumentException("Ce visionnage est abandonné : « Reprendre » le continue avec ses épisodes cochés."),
                _ => Begin(seen, viewerId, today),
            };
        }
        if (viewing.StartedOn is { } started && seen < started) throw new ArgumentException("Un épisode se coche après le début du visionnage.");
        foreach (var episode in episodes) viewing.Tick(episode.Id, seen);
        UpdatedAt = now;
    }

    /// <summary>« Vu jusqu'ici » : ticks the episode and every episode before it not ticked yet.</summary>
    public void TickUpTo(Guid episodeId, DateOnly? day, Guid viewerId, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        var target = FindEpisode(episodeId);
        var current = CurrentViewing;
        var ids = OrderedEpisodes
            .TakeWhile(e => e.Season < target.Season || (e.Season == target.Season && e.Number <= target.Number))
            .Where(e => current is null || !current.HasTick(e.Id))
            .Select(e => e.Id).ToList();
        if (ids.Count == 0) throw new ArgumentException("Ces épisodes sont déjà cochés.");
        Tick(ids, day, viewerId, today, now);
    }

    public void Untick(Guid episodeId, DateTimeOffset now)
    {
        RequireSeries();
        var episode = FindEpisode(episodeId);
        var viewing = CurrentViewing ?? throw new ArgumentException("Les coches d'un visionnage terminé ou abandonné ne se changent plus.");
        if (!viewing.RemoveTick(episode.Id)) throw new ArgumentException("Cet épisode n'est pas coché.");
        UpdatedAt = now;
    }

    /// <summary>A 0..10 rating (null removes it) for a season, in the viewing shown (in progress, else the last one).</summary>
    public void RateSeason(int season, int? rating, DateTimeOffset now)
    {
        RequireSeries();
        if (!_episodes.Any(e => e.Season == season)) throw new ArgumentException("Saison introuvable pour cette série.");
        if (rating is < 0 or > 10) throw new ArgumentException("Note : un entier de 0 à 10.");
        var viewing = ShownViewing ?? throw new ArgumentException("Une saison se note dans un visionnage : coche d'abord un épisode.");
        viewing.RateSeason(season, rating);
        UpdatedAt = now;
    }
}
