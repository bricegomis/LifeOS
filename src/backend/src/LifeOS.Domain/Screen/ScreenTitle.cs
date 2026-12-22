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
public sealed partial class ScreenTitle : Entity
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
