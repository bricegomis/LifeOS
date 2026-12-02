using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>
/// A film or a series of the household's library (ADR 0025), owned by a household profile. Its state is never stored:
/// the last viewing decides, else a pending suggestion of the assistant, the « pas pour moi » mark or « à voir ».
/// A series has numbered seasons of numbered episodes and is followed episode by episode: each viewing keeps its own
/// dated ticks and its own season ratings, so watching again starts from zero and keeps the history.
/// </summary>
public sealed class ScreenTitle : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxNotesLength = 4000;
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
    public Guid MemberProfileId { get; private set; }
    public string Kind { get; private set; } = "film";
    public string Title { get; private set; } = "";
    public int? Year { get; private set; }
    public int? DurationMinutes { get; private set; }
    /// <summary>running, ended or cancelled for a series; null for a film.</summary>
    public string? Production { get; private set; }
    public List<string> Genres { get; private set; } = [];
    public string? Notes { get; private set; }
    public bool NotWanted { get; private set; }
    public string? NotWantedReason { get; private set; }
    /// <summary>The day the assistant suggested the title, while the suggestion waits for an answer.</summary>
    public DateOnly? SuggestedOn { get; private set; }
    /// <summary>Why the assistant suggested it; kept once the suggestion is accepted.</summary>
    public string? SuggestionReason { get; private set; }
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

    /// <summary>suggested, towatch, watching, uptodate, watched, abandoned or notwanted.</summary>
    public string State
    {
        get
        {
            var last = LastViewing;
            if (last is null) return SuggestedOn is not null ? "suggested" : NotWanted ? "notwanted" : "towatch";
            if (last.Outcome != "watching") return last.Outcome;
            return NextEpisode is null && Production == "running" ? "uptodate" : "watching";
        }
    }

    /// <summary>The rating of the latest viewing that has one.</summary>
    public int? LastRating => OrderedViewings.Reverse().Select(v => v.Rating).FirstOrDefault(r => r is not null);

    private ScreenTitle() { }

    public static ScreenTitle Create(Guid householdId, Guid memberProfileId, string kind, string title, int? year, int? durationMinutes,
        string? production, IEnumerable<string>? genres, string? notes, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        if (memberProfileId == Guid.Empty) throw new ArgumentException("Profil obligatoire.");
        var code = string.IsNullOrWhiteSpace(kind) ? "" : kind.Trim();
        if (!Kinds.ContainsKey(code)) throw new ArgumentException("Type : film ou series.");
        var item = new ScreenTitle { Id = Guid.NewGuid(), HouseholdId = householdId, MemberProfileId = memberProfileId, Kind = code, CreatedAt = now };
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
    /// starts one, which lifts « pas pour moi » and a pending suggestion; a title already seen is watched again with
    /// <see cref="StartViewing"/>, an abandoned one is resumed with <see cref="Resume"/>.
    /// </summary>
    public void Tick(IEnumerable<Guid> episodeIds, DateOnly? day, DateOnly today, DateTimeOffset now)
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
                _ => Begin(seen, today),
            };
        }
        if (viewing.StartedOn is { } started && seen < started) throw new ArgumentException("Un épisode se coche après le début du visionnage.");
        foreach (var episode in episodes) viewing.Tick(episode.Id, seen);
        UpdatedAt = now;
    }

    /// <summary>« Vu jusqu'ici » : ticks the episode and every episode before it not ticked yet.</summary>
    public void TickUpTo(Guid episodeId, DateOnly? day, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        var target = FindEpisode(episodeId);
        var current = CurrentViewing;
        var ids = OrderedEpisodes
            .TakeWhile(e => e.Season < target.Season || (e.Season == target.Season && e.Number <= target.Number))
            .Where(e => current is null || !current.HasTick(e.Id))
            .Select(e => e.Id).ToList();
        if (ids.Count == 0) throw new ArgumentException("Ces épisodes sont déjà cochés.");
        Tick(ids, day, today, now);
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
    public ScreenViewing StartViewing(DateOnly? day, DateOnly today, DateTimeOffset now)
    {
        RequireSeries();
        if (CurrentViewing is not null) throw new ArgumentException("Un visionnage est déjà en cours.");
        var start = day ?? today;
        if (start > today) throw new ArgumentException("Un visionnage ne commence pas dans le futur.");
        if (LastViewing?.FinishedOn is { } previous && start < previous)
            throw new ArgumentException("Un nouveau visionnage commence après la fin du précédent.");
        var viewing = Begin(start, today);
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
    /// Seen to the end, with an optional rating 0..10 (0 is a rating) and review: a series closes its viewing in progress,
    /// a film gets a new viewing of that day.
    /// </summary>
    public void Finish(DateOnly? day, int? rating, string? review, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("watched", end, today, rating, review, null);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "watched", end, end, rating, review, null, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>The user stopped watching (« Abandonné »), with an optional reason: a series closes its viewing in progress,
    /// a film gets an abandoned viewing of that day.</summary>
    public void Abandon(DateOnly? day, string? reason, DateOnly today, DateTimeOffset now)
    {
        var end = day ?? today;
        if (IsSeries)
        {
            var viewing = CurrentViewing ?? throw new ArgumentException("Aucun visionnage en cours pour cette série.");
            viewing.Close("abandoned", end, today, null, null, reason);
        }
        else
        {
            AddViewing(ScreenViewing.Past(NextPosition(), "abandoned", end, end, null, null, reason, today));
            ClearMarks();
        }
        UpdatedAt = now;
    }

    /// <summary>
    /// A viewing already over (« vu en 2020 », an import): watched or abandoned, dates optional, after the other viewings.
    /// For a series, <paramref name="allEpisodes"/> ticks every known episode, on the end day when there is one.
    /// </summary>
    public ScreenViewing AddPastViewing(string outcome, DateOnly? startedOn, DateOnly? finishedOn, int? rating, string? review, string? reason,
        bool allEpisodes, DateOnly today, DateTimeOffset now)
    {
        if (CurrentViewing is not null) throw new ArgumentException("Termine ou abandonne d'abord le visionnage en cours.");
        if (outcome is not ("watched" or "abandoned")) throw new ArgumentException("Issue d'un visionnage passé : watched ou abandoned.");
        if (allEpisodes && !IsSeries) throw new ArgumentException("Seule une série a des épisodes à cocher.");
        var viewing = AddViewing(ScreenViewing.Past(NextPosition(), outcome, startedOn, finishedOn, rating, review, reason, today));
        if (allEpisodes) foreach (var episode in _episodes) viewing.Tick(episode.Id, finishedOn);
        ClearMarks();
        UpdatedAt = now;
        return viewing;
    }

    /// <summary>Corrects the dates, rating, review or reason of a viewing; its outcome does not change here.</summary>
    public void UpdateViewing(Guid viewingId, DateOnly? startedOn, DateOnly? finishedOn, int? rating, string? review, string? reason,
        DateOnly today, DateTimeOffset now)
    {
        FindViewing(viewingId).Correct(startedOn, finishedOn, rating, review, reason, today);
        UpdatedAt = now;
    }

    public void RemoveViewing(Guid viewingId, DateTimeOffset now)
    {
        _viewings.Remove(FindViewing(viewingId));
        UpdatedAt = now;
    }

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

    /// <summary>The assistant suggests the title, with its reason; only a title never started nor set aside.</summary>
    public void Suggest(string reason, DateOnly today, DateTimeOffset now)
    {
        if (_viewings.Count > 0) throw new ArgumentException("Ce titre est déjà commencé ou vu : il ne se suggère pas.");
        if (NotWanted) throw new ArgumentException("Ce titre est « Pas pour moi » : il ne se suggère plus.");
        SuggestionReason = Clean(reason, MaxSuggestionLength, "Raison de la suggestion")
            ?? throw new ArgumentException("Une suggestion donne sa raison.");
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
    }

    public static bool IsImdbId(string id) =>
        id.Length is >= 3 and <= 20 && id.StartsWith("tt", StringComparison.Ordinal) && id[2..].All(char.IsAsciiDigit);

    internal static string? Clean(string? text, int max, string label)
    {
        var value = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (value?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return value;
    }

    private ScreenViewing Begin(DateOnly start, DateOnly today)
    {
        if (start > today) throw new ArgumentException("Un visionnage ne commence pas dans le futur.");
        var viewing = AddViewing(ScreenViewing.Begin(NextPosition(), start));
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

/// <summary>
/// One time the title is seen in full, in order: in progress (a series only), watched or abandoned. Dates are optional for
/// a past viewing; a rating 0..10 and a review belong to a watched viewing, a reason to an abandoned one. A series viewing
/// keeps its dated episode ticks and its season ratings.
/// </summary>
public sealed class ScreenViewing
{
    public const int MaxReviewLength = 4000;

    private readonly List<EpisodeTick> _ticks = [];
    private readonly List<SeasonRating> _seasonRatings = [];

    public Guid Id { get; private set; }
    public int Position { get; private set; }
    public string Outcome { get; private set; } = "watching";
    public DateOnly? StartedOn { get; private set; }
    public DateOnly? FinishedOn { get; private set; }
    public int? Rating { get; private set; }
    public string? Review { get; private set; }
    public string? AbandonReason { get; private set; }
    public IReadOnlyList<EpisodeTick> Ticks => _ticks;
    public IReadOnlyList<SeasonRating> SeasonRatings => _seasonRatings;

    private ScreenViewing() { }

    internal static ScreenViewing Begin(int position, DateOnly startedOn) =>
        new() { Id = Guid.NewGuid(), Position = position, Outcome = "watching", StartedOn = startedOn };

    internal static ScreenViewing Past(int position, string outcome, DateOnly? startedOn, DateOnly? finishedOn, int? rating,
        string? review, string? reason, DateOnly today)
    {
        var viewing = new ScreenViewing { Id = Guid.NewGuid(), Position = position, Outcome = outcome };
        viewing.Correct(startedOn, finishedOn, rating, review, reason, today);
        return viewing;
    }

    public bool HasTick(Guid episodeId) => _ticks.Any(t => t.EpisodeId == episodeId);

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

    internal void Close(string outcome, DateOnly finishedOn, DateOnly today, int? rating, string? review, string? reason)
    {
        var previous = Outcome;
        Outcome = outcome;
        try
        {
            Correct(StartedOn, finishedOn, rating, review, reason, today);
        }
        catch (ArgumentException)
        {
            Outcome = previous;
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

    internal void Correct(DateOnly? startedOn, DateOnly? finishedOn, int? rating, string? review, string? reason, DateOnly today)
    {
        if (Outcome == "watching")
        {
            if (startedOn is null) throw new ArgumentException("Un visionnage en cours a une date de début.");
            if (finishedOn is not null) throw new ArgumentException("Un visionnage en cours n'a pas de date de fin.");
            if (rating is not null || !string.IsNullOrWhiteSpace(review))
                throw new ArgumentException("La note et l'avis se donnent en terminant le visionnage.");
        }
        if (startedOn > today || finishedOn > today) throw new ArgumentException("Un visionnage ne se date pas dans le futur.");
        if (startedOn is { } s && finishedOn is { } f && f < s) throw new ArgumentException("La fin d'un visionnage vient après son début.");
        if (rating is < 0 or > 10) throw new ArgumentException("Note : un entier de 0 à 10.");
        if (Outcome == "abandoned" && rating is not null) throw new ArgumentException("Un visionnage abandonné n'est pas noté.");
        StartedOn = startedOn;
        FinishedOn = finishedOn;
        Rating = Outcome == "watched" ? rating : null;
        Review = Outcome == "watched" ? ScreenTitle.Clean(review, MaxReviewLength, "Avis") : null;
        AbandonReason = Outcome == "abandoned" ? ScreenTitle.Clean(reason, ScreenTitle.MaxReasonLength, "Raison") : null;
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

