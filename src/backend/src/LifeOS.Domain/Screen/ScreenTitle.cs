using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>
/// A film or a series of the household's library (ADR 0025), shared by the household. Its state is never stored and
/// depends on the profile (<see cref="StateFor"/>): the profile's last viewing decides, else a pending suggestion of the
/// assistant, the « pas pour moi » mark (both for the whole household) or « à voir ». Every viewing lists the profiles who
/// saw it, each with their own rating and review; a film is often seen together, a series is followed by one profile.
/// A series has numbered seasons of numbered episodes and is followed episode by episode: each viewing keeps its own
/// dated ticks and its own season ratings, so watching again starts from zero and keeps the history.
/// </summary>
public sealed class ScreenTitle : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxNotesLength = 4000;
    public const int MaxSummaryLength = 4000;
    public const int MaxGenres = 10;
    public const int MaxGenreLength = 40;
    public const int MaxReasonLength = 300;
    public const int MaxSuggestionLength = 600;
    public const int MaxViewings = 50;
    public const int MaxSeasons = 100;
    public const int MaxEpisodesPerSeason = 200;
    public const int MaxEpisodes = 3000;
    public const int MinYear = 1870;
    public const int MaxYear = 2100;
    public const int MaxDurationMinutes = 1000;

    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["film"] = "Film",
        ["series"] = "Série",
    };

    public static readonly IReadOnlyDictionary<string, string> Productions = new Dictionary<string, string>
    {
        ["running"] = "En production",
        ["ended"] = "Terminée",
        ["cancelled"] = "Annulée",
    };

    public static readonly IReadOnlyDictionary<string, string> States = new Dictionary<string, string>
    {
        ["suggested"] = "Suggéré",
        ["towatch"] = "À voir",
        ["watching"] = "En cours",
        ["uptodate"] = "À jour",
        ["watched"] = "Vu",
        ["abandoned"] = "Abandonné",
        ["notwanted"] = "Pas pour moi",
    };

    private readonly List<ScreenEpisode> _episodes = [];
    private readonly List<ScreenViewing> _viewings = [];

    public Guid HouseholdId { get; private set; }
    public string Kind { get; private set; } = "film";
    public string Title { get; private set; } = "";
    public int? Year { get; private set; }
    public int? DurationMinutes { get; private set; }
    /// <summary>running, ended or cancelled for a series; null for a film.</summary>
    public string? Production { get; private set; }
    public List<string> Genres { get; private set; } = [];
    public string? Notes { get; private set; }
    /// <summary>The French plot summary: TMDB's synopsis, or a text written by the user or the assistant.</summary>
    public string? Summary { get; private set; }
    /// <summary>The summary is TMDB's: a later lookup refreshes it and a lost match clears it; a written one is never replaced.</summary>
    public bool SummaryFromTmdb { get; private set; }
    public bool NotWanted { get; private set; }
    public string? NotWantedReason { get; private set; }
    /// <summary>The day the assistant suggested the title, while the suggestion waits for an answer.</summary>
    public DateOnly? SuggestedOn { get; private set; }
    /// <summary>Why the assistant suggested it; kept once the suggestion is accepted.</summary>
    public string? SuggestionReason { get; private set; }
    /// <summary>The profiles the suggestion is made for (the user, the children…); kept with the reason.</summary>
    public List<Guid> SuggestedFor { get; private set; } = [];
    public string? ImagePath { get; private set; }
    public string? ImageContentType { get; private set; }
    /// <summary>The title's id on TMDB, found from the title, year and type, or given by hand to fix a wrong match.</summary>
    public int? TmdbId { get; private set; }
    public string? ImdbId { get; private set; }
    /// <summary>What the public thinks (ADR 0027): TMDB and IMDb on 10, Rotten Tomatoes and Metacritic on 100.</summary>
    public decimal? TmdbRating { get; private set; }
    public int? TmdbVotes { get; private set; }
    public decimal? ImdbRating { get; private set; }
    public int? ImdbVotes { get; private set; }
    public int? RottenTomatoes { get; private set; }
    public int? Metacritic { get; private set; }
    /// <summary>When the rating sites last answered for this title; null = to look up (new, renamed or rematched title).</summary>
    public DateTimeOffset? RatingsCheckedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<ScreenEpisode> Episodes => _episodes;
    public IReadOnlyList<ScreenViewing> Viewings => _viewings;
    public IEnumerable<ScreenEpisode> OrderedEpisodes => _episodes.OrderBy(e => e.Season).ThenBy(e => e.Number);
    public IEnumerable<ScreenViewing> OrderedViewings => _viewings.OrderBy(v => v.Position);
    public bool IsSeries => Kind == "series";
    public bool HasImage => ImagePath is not null;
    public ScreenViewing? LastViewing => _viewings.MaxBy(v => v.Position);
    public ScreenViewing? CurrentViewing => _viewings.SingleOrDefault(v => v.Outcome == "watching");
    /// <summary>The viewing whose ticks and season ratings the page shows: the one in progress, else the last one.</summary>
    public ScreenViewing? ShownViewing => CurrentViewing ?? LastViewing;

    /// <summary>
    /// The first episode not ticked in the viewing in progress; without one, the first episode of a series never started.
    /// </summary>
    public ScreenEpisode? NextEpisode
    {
        get
        {
            if (!IsSeries) return null;
            if (CurrentViewing is { } current) return OrderedEpisodes.FirstOrDefault(e => !current.HasTick(e.Id));
            return LastViewing is null ? OrderedEpisodes.FirstOrDefault() : null;
        }
    }

    /// <summary>
    /// suggested, towatch, watching, uptodate, watched, abandoned or notwanted, whoever watched: the last viewing decides.
    /// A profile's own state is <see cref="StateFor"/>.
    /// </summary>
    public string State => StateOf(LastViewing);

    /// <summary>The state for one profile: their last viewing decides, else the household's marks (suggested, not wanted).</summary>
    public string StateFor(Guid profileId) => StateOf(LastViewingOf(profileId));

    private string StateOf(ScreenViewing? last)
    {
        if (last is null) return SuggestedOn is not null ? "suggested" : NotWanted ? "notwanted" : "towatch";
        if (last.Outcome != "watching") return last.Outcome;
        return NextEpisode is null && Production == "running" ? "uptodate" : "watching";
    }

    /// <summary>The viewings a profile is part of, oldest first.</summary>
    public IEnumerable<ScreenViewing> ViewingsOf(Guid profileId) => OrderedViewings.Where(v => v.HasViewer(profileId));

    public ScreenViewing? LastViewingOf(Guid profileId) => ViewingsOf(profileId).LastOrDefault();

    /// <summary>The profile saw the title to the end at least once.</summary>
    public bool SeenBy(Guid profileId) => _viewings.Any(v => v.Outcome == "watched" && v.HasViewer(profileId));

    /// <summary>The profile's rating in their latest viewing that has one.</summary>
    public int? LastRatingOf(Guid profileId) =>
        ViewingsOf(profileId).Reverse().Select(v => v.ViewerOf(profileId)!.Rating).FirstOrDefault(r => r is not null);

    private ScreenTitle() { }

    public static ScreenTitle Create(Guid householdId, string kind, string title, int? year, int? durationMinutes,
        string? production, IEnumerable<string>? genres, string? notes, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var code = string.IsNullOrWhiteSpace(kind) ? "" : kind.Trim();
        if (!Kinds.ContainsKey(code)) throw new ArgumentException("Type : film ou series.");
        var item = new ScreenTitle { Id = Guid.NewGuid(), HouseholdId = householdId, Kind = code, CreatedAt = now };
        item.Update(title, year, durationMinutes, production, genres, notes, now);
        return item;
    }

    /// <summary>Replaces the card; the type never changes. A series without a production status is « en production ».</summary>
    public void Update(string title, int? year, int? durationMinutes, string? production, IEnumerable<string>? genres, string? notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Titre obligatoire ({MaxTitleLength} caractères maximum).");
        if (year is < MinYear or > MaxYear) throw new ArgumentException($"Année : de {MinYear} à {MaxYear}.");
        if (durationMinutes is not null && IsSeries) throw new ArgumentException("La durée se donne pour un film.");
        if (durationMinutes is < 1 or > MaxDurationMinutes) throw new ArgumentException($"Durée : de 1 à {MaxDurationMinutes} minutes.");
        string? status = null;
        if (IsSeries)
        {
            status = string.IsNullOrWhiteSpace(production) ? "running" : production.Trim();
            if (!Productions.ContainsKey(status)) throw new ArgumentException("Statut de production : running, ended ou cancelled.");
        }
        else if (!string.IsNullOrWhiteSpace(production))
        {
            throw new ArgumentException("Le statut de production se donne pour une série.");
        }
        if (Title.Length > 0 && (Title != title.Trim() || Year != year)) ForgetMatch();
        Title = title.Trim();
        Year = year;
        DurationMinutes = durationMinutes;
        Production = status;
        Genres = CleanGenres(genres);
        Notes = Clean(notes, MaxNotesLength, "Notes");
        UpdatedAt = now;
    }

    /// <summary>Free household genres: trimmed, without duplicates (case ignored), 10 at most.</summary>
    public static List<string> CleanGenres(IEnumerable<string>? genres)
    {
        var clean = (genres ?? []).Select(g => g?.Trim() ?? "").Where(g => g.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean.Count > MaxGenres) throw new ArgumentException($"Un titre porte au plus {MaxGenres} genres.");
        if (clean.Any(g => g.Length > MaxGenreLength)) throw new ArgumentException($"Un genre fait au plus {MaxGenreLength} caractères.");
        return clean;
    }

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
        if (items.Count == 0) throw new ArgumentException("Donnez au moins un épisode.");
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

    // Viewings

    /// <summary>Starts a new viewing of a series without ticks (watching it again, or from the start); « Revoir ».</summary>
    public ScreenViewing StartViewing(DateOnly? day, Guid viewerId, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        if (CurrentViewing is not null) throw new ArgumentException("Un visionnage est déjà en cours.");
        var start = day ?? today;
        if (start > today) throw new ArgumentException("Un visionnage ne commence pas dans le futur.");
        if (LastViewing?.FinishedOn is { } previous && start < previous)
            throw new ArgumentException("Un nouveau visionnage commence après la fin du précédent.");
        var viewing = Begin(start, viewerId, today);
        UpdatedAt = now;
        return viewing;
    }

    /// <summary>Reopens the abandoned last viewing of a series, its ticks and season ratings kept; « Reprendre ».</summary>
    public void Resume(DateTimeOffset now)
    {
        if (!IsSeries) throw new ArgumentException("Un film abandonné se marque « Vu en entier ».");
        if (CurrentViewing is not null) throw new ArgumentException("Un visionnage est déjà en cours.");
        var last = LastViewing;
        if (last?.Outcome != "abandoned") throw new ArgumentException("Seul un visionnage abandonné se reprend.");
        last.Reopen();
        UpdatedAt = now;
    }

    /// <summary>
    /// Seen to the end, each profile with an optional rating 0..10 (0 is a rating) and review: a series closes its viewing in
    /// progress (one profile, the one following it), a film gets a new viewing of that day for the profiles given.
    /// </summary>
    public void Finish(DateOnly? day, IReadOnlyList<ViewerInput> viewers, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("watched", end, today, null, viewers, HouseholdId, IsSeries);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "watched", end, end, null, viewers, HouseholdId, IsSeries, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>
    /// Stopped before the end (« Abandonné »), with an optional reason: a series closes its viewing in progress, a film gets an
    /// abandoned viewing of that day for the profiles given.
    /// </summary>
    public void Abandon(DateOnly? day, IReadOnlyList<Guid> profileIds, string? reason, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("abandoned", end, today, reason, null, HouseholdId, IsSeries);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "abandoned", end, end, reason, Unrated(profileIds), HouseholdId, IsSeries, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>
    /// A viewing already over (« vu en 2020 », an import): watched or abandoned, dates optional, after the other viewings.
    /// For a series, <paramref name="allEpisodes"/> ticks every known episode, on the end day when there is one.
    /// </summary>
    public ScreenViewing AddPastViewing(string outcome, DateOnly? startedOn, DateOnly? finishedOn, IReadOnlyList<ViewerInput> viewers,
        string? reason, bool allEpisodes, DateOnly today, DateTimeOffset now)
    {
        if (CurrentViewing is not null) throw new ArgumentException("Termine ou abandonne d'abord le visionnage en cours.");
        if (outcome is not ("watched" or "abandoned")) throw new ArgumentException("Issue d'un visionnage passé : watched ou abandoned.");
        if (allEpisodes && !IsSeries) throw new ArgumentException("Seule une série a des épisodes à cocher.");
        var viewing = AddViewing(ScreenViewing.Past(NextPosition(), outcome, startedOn, finishedOn, reason, viewers, HouseholdId, IsSeries, today));
        if (allEpisodes) foreach (var episode in _episodes) viewing.Tick(episode.Id, finishedOn);
        ClearMarks();
        UpdatedAt = now;
        return viewing;
    }

    /// <summary>
    /// Corrects the dates or the reason of a viewing and, when <paramref name="viewers"/> is given, who saw it with their
    /// ratings and reviews (the list replaces the previous one); its outcome does not change here.
    /// </summary>
    public void UpdateViewing(Guid viewingId, DateOnly? startedOn, DateOnly? finishedOn, string? reason, IReadOnlyList<ViewerInput>? viewers,
        DateOnly today, DateTimeOffset now)
    {
        var viewing = FindViewing(viewingId);
        viewing.Correct(startedOn, finishedOn, reason, today);
        if (viewers is not null) viewing.SetViewers(viewers, HouseholdId, IsSeries);
        UpdatedAt = now;
    }

    public void RemoveViewing(Guid viewingId, DateTimeOffset now)
    {
        _viewings.Remove(FindViewing(viewingId));
        UpdatedAt = now;
    }

    /// <summary>
    /// The library's quick « Vu » for a film: a viewing of today for the profiles given who never saw it to the end.
    /// </summary>
    public void MarkSeen(IReadOnlyList<Guid> profileIds, DateOnly today, DateTimeOffset now)
    {
        if (IsSeries) throw new ArgumentException("Une série se termine ou se coche épisode par épisode.");
        var missing = profileIds.Distinct().Where(p => !SeenBy(p)).ToList();
        if (missing.Count == 0) throw new ArgumentException("Déjà vu par ces profils.");
        Finish(today, Unrated(missing), today, now);
    }

    /// <summary>
    /// Undoes the quick « Vu » of a film: each profile given leaves their last viewing seen to the end; a viewing left
    /// without anyone is removed.
    /// </summary>
    public void UnmarkSeen(IReadOnlyList<Guid> profileIds, DateTimeOffset now)
    {
        if (IsSeries) throw new ArgumentException("Une série se décoche en retirant son visionnage.");
        var changed = false;
        foreach (var profileId in profileIds.Distinct())
        {
            var viewing = OrderedViewings.LastOrDefault(v => v.Outcome == "watched" && v.HasViewer(profileId));
            if (viewing is null) continue;
            viewing.RemoveViewer(profileId);
            if (viewing.Viewers.Count == 0) _viewings.Remove(viewing);
            changed = true;
        }
        if (!changed) throw new ArgumentException("Aucun de ces profils n'a vu ce film.");
        UpdatedAt = now;
    }

    private static List<ViewerInput> Unrated(IEnumerable<Guid> profileIds) => profileIds.Select(p => new ViewerInput(p, null, null)).ToList();

    // Marks

    /// <summary>Set aside on purpose (« Pas pour moi »), only a title never started; it also answers a pending suggestion.</summary>
    public void MarkNotWanted(string? reason, DateTimeOffset now)
    {
        if (_viewings.Count > 0) throw new ArgumentException("Un titre déjà commencé ne passe pas en « Pas pour moi » : abandonne-le.");
        NotWanted = true;
        NotWantedReason = Clean(reason, MaxReasonLength, "Raison");
        SuggestedOn = null;
        UpdatedAt = now;
    }

    public void ClearNotWanted(DateTimeOffset now)
    {
        NotWanted = false;
        NotWantedReason = null;
        UpdatedAt = now;
    }

    /// <summary>
    /// The assistant suggests the title for some profiles, with its reason; only a title never started nor set aside.
    /// </summary>
    public void Suggest(string reason, IReadOnlyList<Guid> forProfiles, DateOnly today, DateTimeOffset now)
    {
        if (_viewings.Count > 0) throw new ArgumentException("Ce titre est déjà commencé ou vu : il ne se suggère pas.");
        if (NotWanted) throw new ArgumentException("Ce titre est « Pas pour moi » : il ne se suggère plus.");
        var profiles = forProfiles.Where(p => p != Guid.Empty).Distinct().ToList();
        if (profiles.Count == 0) throw new ArgumentException("Une suggestion dit pour quel profil elle est faite.");
        SuggestionReason = Clean(reason, MaxSuggestionLength, "Raison de la suggestion")
            ?? throw new ArgumentException("Une suggestion donne sa raison.");
        SuggestedFor = profiles;
        SuggestedOn = today;
        UpdatedAt = now;
    }

    /// <summary>Accepts a pending suggestion: the title goes to « À voir », the reason is kept.</summary>
    public void AcceptSuggestion(DateTimeOffset now)
    {
        if (SuggestedOn is null) throw new ArgumentException("Aucune suggestion en attente pour ce titre.");
        SuggestedOn = null;
        UpdatedAt = now;
    }

    public void SetImage(string imagePath, string imageContentType)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || imagePath.Length > 500) throw new ArgumentException("Référence d'image invalide.");
        if (imageContentType is not ("image/jpeg" or "image/png" or "image/webp")) throw new ArgumentException("Format d'image invalide.");
        ImagePath = imagePath;
        ImageContentType = imageContentType;
    }

    public void RemoveImage()
    {
        ImagePath = null;
        ImageContentType = null;
    }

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

    internal static string? Clean(string? text, int max, string label)
    {
        var value = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (value?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return value;
    }

    private ScreenViewing Begin(DateOnly start, Guid viewerId, DateOnly today)
    {
        if (start > today) throw new ArgumentException("Un visionnage ne commence pas dans le futur.");
        var viewing = AddViewing(ScreenViewing.Begin(NextPosition(), start, viewerId, HouseholdId));
        ClearMarks();
        return viewing;
    }

    private void ClearMarks()
    {
        NotWanted = false;
        NotWantedReason = null;
        SuggestedOn = null;
    }

    private void RequireSeries()
    {
        if (!IsSeries) throw new ArgumentException("Un film n'a ni saisons ni épisodes.");
    }

    private void CheckEpisodeRoom(int added)
    {
        if (_episodes.Count + added > MaxEpisodes) throw new ArgumentException($"Une série garde au plus {MaxEpisodes} épisodes.");
    }

    private ScreenViewing AddViewing(ScreenViewing viewing)
    {
        if (_viewings.Count >= MaxViewings) throw new ArgumentException($"Un titre garde au plus {MaxViewings} visionnages.");
        _viewings.Add(viewing);
        return viewing;
    }

    private int NextPosition() => _viewings.Count == 0 ? 0 : _viewings.Max(v => v.Position) + 1;

    private ScreenEpisode FindEpisode(Guid id) =>
        _episodes.SingleOrDefault(e => e.Id == id) ?? throw new ArgumentException("Épisode introuvable pour cette série.");

    private ScreenViewing FindViewing(Guid id) =>
        _viewings.SingleOrDefault(v => v.Id == id) ?? throw new ArgumentException("Visionnage introuvable pour ce titre.");
}

/// <summary>An episode given by the assistant or the user: its number in the season, an optional title and air day.</summary>
public sealed record EpisodeInfo(int Number, string? Title, DateOnly? AiredOn);

/// <summary>One episode of a series: season and number, optional title and air day.</summary>
public sealed class ScreenEpisode
{
    public const int MaxTitleLength = 200;

    public Guid Id { get; private set; }
    public int Season { get; private set; }
    public int Number { get; private set; }
    public string? Title { get; private set; }
    public DateOnly? AiredOn { get; private set; }

    private ScreenEpisode() { }

    internal ScreenEpisode(Guid id, int season, int number, string? title, DateOnly? airedOn)
    {
        Id = id;
        Season = season;
        Number = number;
        Update(title, airedOn);
    }

    internal void Update(string? title, DateOnly? airedOn)
    {
        Title = ScreenTitle.Clean(title, MaxTitleLength, "Titre de l'épisode");
        AiredOn = airedOn;
    }
}

/// <summary>A profile who saw a viewing, with their optional rating 0..10 and review.</summary>
public sealed record ViewerInput(Guid MemberProfileId, int? Rating, string? Review);

/// <summary>
/// One time the title is seen in full, in order: in progress (a series only), watched or abandoned. Dates are optional for
/// a past viewing, a reason belongs to an abandoned one. It lists the profiles who saw it (a series viewing has one), each
/// with a rating 0..10 and a review when it was watched to the end. A series viewing keeps its dated episode ticks and its
/// season ratings.
/// </summary>
public sealed class ScreenViewing
{
    public const int MaxReviewLength = 4000;

    private readonly List<EpisodeTick> _ticks = [];
    private readonly List<SeasonRating> _seasonRatings = [];
    private readonly List<ScreenViewer> _viewers = [];

    public Guid Id { get; private set; }
    public int Position { get; private set; }
    public string Outcome { get; private set; } = "watching";
    public DateOnly? StartedOn { get; private set; }
    public DateOnly? FinishedOn { get; private set; }
    public string? AbandonReason { get; private set; }
    public IReadOnlyList<EpisodeTick> Ticks => _ticks;
    public IReadOnlyList<SeasonRating> SeasonRatings => _seasonRatings;
    public IReadOnlyList<ScreenViewer> Viewers => _viewers;

    private ScreenViewing() { }

    internal static ScreenViewing Begin(int position, DateOnly startedOn, Guid viewerId, Guid householdId)
    {
        var viewing = new ScreenViewing { Id = Guid.NewGuid(), Position = position, Outcome = "watching", StartedOn = startedOn };
        viewing.SetViewers([new ViewerInput(viewerId, null, null)], householdId, true);
        return viewing;
    }

    internal static ScreenViewing Past(int position, string outcome, DateOnly? startedOn, DateOnly? finishedOn, string? reason,
        IReadOnlyList<ViewerInput> viewers, Guid householdId, bool series, DateOnly today)
    {
        var viewing = new ScreenViewing { Id = Guid.NewGuid(), Position = position, Outcome = outcome };
        viewing.Correct(startedOn, finishedOn, reason, today);
        viewing.SetViewers(viewers, householdId, series);
        return viewing;
    }

    public bool HasTick(Guid episodeId) => _ticks.Any(t => t.EpisodeId == episodeId);

    public bool HasViewer(Guid profileId) => _viewers.Any(v => v.MemberProfileId == profileId);

    public ScreenViewer? ViewerOf(Guid profileId) => _viewers.SingleOrDefault(v => v.MemberProfileId == profileId);

    internal void Tick(Guid episodeId, DateOnly? day)
    {
        var tick = _ticks.SingleOrDefault(t => t.EpisodeId == episodeId);
        if (tick is null) _ticks.Add(new EpisodeTick(episodeId, day));
    }

    internal bool RemoveTick(Guid episodeId) => _ticks.RemoveAll(t => t.EpisodeId == episodeId) > 0;

    internal void RateSeason(int season, int? rating)
    {
        _seasonRatings.RemoveAll(r => r.Season == season);
        if (rating is { } value) _seasonRatings.Add(new SeasonRating(season, value));
    }

    /// <summary>Ends the viewing in progress; <paramref name="viewers"/> (null = unchanged) gives the ratings and reviews.</summary>
    internal void Close(string outcome, DateOnly finishedOn, DateOnly today, string? reason, IReadOnlyList<ViewerInput>? viewers,
        Guid householdId, bool series)
    {
        var previous = Outcome;
        Outcome = outcome;
        try
        {
            Correct(StartedOn, finishedOn, reason, today);
            if (viewers is not null) SetViewers(viewers, householdId, series);
        }
        catch (ArgumentException)
        {
            Outcome = previous;
            FinishedOn = null;
            AbandonReason = null;
            throw;
        }
    }

    internal void Reopen()
    {
        Outcome = "watching";
        FinishedOn = null;
        AbandonReason = null;
        StartedOn ??= _ticks.Min(t => t.WatchedOn);
        if (StartedOn is null) throw new ArgumentException("Ce visionnage n'a pas de date de début : corrige-le avant de le reprendre.");
    }

    internal void Correct(DateOnly? startedOn, DateOnly? finishedOn, string? reason, DateOnly today)
    {
        if (Outcome == "watching")
        {
            if (startedOn is null) throw new ArgumentException("Un visionnage en cours a une date de début.");
            if (finishedOn is not null) throw new ArgumentException("Un visionnage en cours n'a pas de date de fin.");
        }
        if (startedOn > today || finishedOn > today) throw new ArgumentException("Un visionnage ne se date pas dans le futur.");
        if (startedOn is { } s && finishedOn is { } f && f < s) throw new ArgumentException("La fin d'un visionnage vient après son début.");
        StartedOn = startedOn;
        FinishedOn = finishedOn;
        AbandonReason = Outcome == "abandoned" ? ScreenTitle.Clean(reason, ScreenTitle.MaxReasonLength, "Raison") : null;
    }

    /// <summary>
    /// Replaces who saw the viewing: at least one profile, each once, one only for a series; a rating and a review only when
    /// it was watched to the end. A profile already there keeps its row.
    /// </summary>
    internal void SetViewers(IReadOnlyList<ViewerInput> viewers, Guid householdId, bool series)
    {
        if (viewers.Count == 0) throw new ArgumentException("Dis qui a vu ce visionnage : au moins un profil.");
        if (viewers.Any(v => v.MemberProfileId == Guid.Empty)) throw new ArgumentException("Profil obligatoire.");
        if (viewers.Select(v => v.MemberProfileId).Distinct().Count() != viewers.Count)
            throw new ArgumentException("Un profil figure deux fois dans ce visionnage.");
        if (series && viewers.Count != 1) throw new ArgumentException("Une série se suit pour un seul profil.");
        var clean = viewers.Select(v =>
        {
            if (v.Rating is < 0 or > 10) throw new ArgumentException("Note : un entier de 0 à 10.");
            var review = ScreenTitle.Clean(v.Review, MaxReviewLength, "Avis");
            if (Outcome != "watched" && (v.Rating is not null || review is not null))
                throw new ArgumentException(Outcome == "watching"
                    ? "La note et l'avis se donnent en terminant le visionnage."
                    : "Un visionnage abandonné n'est pas noté.");
            return v with { Review = review };
        }).ToList();
        _viewers.RemoveAll(v => clean.All(c => c.MemberProfileId != v.MemberProfileId));
        foreach (var input in clean)
        {
            if (ViewerOf(input.MemberProfileId) is { } existing) existing.Update(input.Rating, input.Review);
            else _viewers.Add(new ScreenViewer(householdId, input.MemberProfileId, input.Rating, input.Review));
        }
    }

    internal void RemoveViewer(Guid profileId) => _viewers.RemoveAll(v => v.MemberProfileId == profileId);
}

/// <summary>A profile of the household who saw a viewing, with their own rating 0..10 and review.</summary>
public sealed class ScreenViewer
{
    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public int? Rating { get; private set; }
    public string? Review { get; private set; }

    private ScreenViewer() { }

    internal ScreenViewer(Guid householdId, Guid memberProfileId, int? rating, string? review)
    {
        Id = Guid.NewGuid();
        HouseholdId = householdId;
        MemberProfileId = memberProfileId;
        Update(rating, review);
    }

    internal void Update(int? rating, string? review)
    {
        Rating = rating;
        Review = review;
    }
}

/// <summary>An episode seen in a viewing, on a day (unknown for an old viewing).</summary>
public sealed class EpisodeTick
{
    public Guid Id { get; private set; }
    public Guid EpisodeId { get; private set; }
    public DateOnly? WatchedOn { get; private set; }

    private EpisodeTick() { }

    internal EpisodeTick(Guid episodeId, DateOnly? watchedOn)
    {
        Id = Guid.NewGuid();
        EpisodeId = episodeId;
        WatchedOn = watchedOn;
    }
}

/// <summary>A season's 0..10 rating within one viewing.</summary>
public sealed class SeasonRating
{
    public Guid Id { get; private set; }
    public int Season { get; private set; }
    public int Rating { get; private set; }

    private SeasonRating() { }

    internal SeasonRating(int season, int rating)
    {
        Id = Guid.NewGuid();
        Season = season;
        Rating = rating;
    }
}

