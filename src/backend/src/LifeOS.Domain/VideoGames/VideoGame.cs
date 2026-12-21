using LifeOS.Domain.Common;

namespace LifeOS.Domain.VideoGames;

/// <summary>
/// A video game of the household's library (ADR 0042). Its state is chosen directly (nothing computes it): suggested by the
/// assistant, wanted, to play, playing, done, dropped or not wanted. Every profile of the household gives it one current
/// rating out of 10 and a comment, replaced when the opinion changes. Play time and progress are typed by hand.
/// </summary>
public sealed class VideoGame : Entity
{
    public const int MaxTitleLength = 200;
    public const int MaxNotesLength = 4000;
    public const int MaxDescriptionLength = 4000;
    public const int MaxPeopleLength = 300;
    public const int MaxGenres = 10;
    public const int MaxGenreLength = 40;
    public const int MaxReasonLength = 300;
    public const int MaxSuggestionLength = 600;
    public const int MaxCommentLength = 1000;
    public const int MaxPlayerCount = 99;
    public const int MaxFinishedDates = 20;
    public const decimal MaxHours = 99999m;
    public const int MinYear = 1950;
    public const int MaxYear = 2100;

    public static readonly IReadOnlyDictionary<string, string> States = new Dictionary<string, string>
    {
        ["suggested"] = "Suggéré",
        ["wanted"] = "Envie",
        ["toplay"] = "À jouer",
        ["playing"] = "En cours",
        ["done"] = "Terminé",
        ["dropped"] = "Abandonné",
        ["notwanted"] = "Pas envie",
    };

    /// <summary>Where the household has or wants the game; a platform missing from this list is added by a change of the code.</summary>
    public static readonly IReadOnlyDictionary<string, string> Platforms = new Dictionary<string, string>
    {
        ["pc"] = "PC",
        ["switch"] = "Switch",
        ["ps5"] = "PS5",
        ["ps4"] = "PS4",
        ["xbox-series"] = "Xbox Series",
        ["xbox-one"] = "Xbox One",
        ["mobile"] = "Mobile",
        ["other"] = "Autre",
    };

    public static readonly IReadOnlyDictionary<string, string> Modes = new Dictionary<string, string>
    {
        ["solo"] = "Solo",
        ["coop-local"] = "Coop local",
        ["coop-online"] = "Coop en ligne",
        ["versus-local"] = "Versus local",
        ["versus-online"] = "Versus en ligne",
    };

    public static readonly int[] PegiAges = [3, 7, 12, 16, 18];

    private readonly List<VideoGameRating> _ratings = [];

    public Guid HouseholdId { get; private set; }
    public string Title { get; private set; } = "";
    public int? Year { get; private set; }
    public string? Developer { get; private set; }
    public string? Publisher { get; private set; }
    /// <summary>Platform codes of <see cref="Platforms"/>.</summary>
    public List<string> PlatformCodes { get; private set; } = [];
    /// <summary>Free household tags (platformer, adventure, RPG…).</summary>
    public List<string> Genres { get; private set; } = [];
    public int? MinPlayers { get; private set; }
    public int? MaxPlayers { get; private set; }
    /// <summary>Mode codes of <see cref="Modes"/>.</summary>
    public List<string> ModeCodes { get; private set; } = [];
    /// <summary>PEGI age: 3, 7, 12, 16 or 18.</summary>
    public int? Pegi { get; private set; }
    /// <summary>What the game is about, apart from the household's notes.</summary>
    public string? Description { get; private set; }
    public string? Notes { get; private set; }
    /// <summary>suggested, wanted, toplay, playing, done, dropped or notwanted.</summary>
    public string State { get; private set; } = "toplay";
    /// <summary>« Très envie » : a wanted game shown first.</summary>
    public bool VeryWanted { get; private set; }
    public string? DroppedReason { get; private set; }
    public string? NotWantedReason { get; private set; }
    /// <summary>The day the assistant suggested the game, while the suggestion waits for an answer.</summary>
    public DateOnly? SuggestedOn { get; private set; }
    /// <summary>Why the assistant suggested it; kept once the suggestion is accepted.</summary>
    public string? SuggestionReason { get; private set; }
    /// <summary>Total play time in hours (one decimal), typed by hand.</summary>
    public decimal? HoursPlayed { get; private set; }
    /// <summary>Progress from 0 to 100 %, typed by hand.</summary>
    public int? Progress { get; private set; }
    public DateOnly? LastPlayedOn { get; private set; }
    /// <summary>The days the game was finished, oldest first; playing it again adds one.</summary>
    public List<DateOnly> FinishedOn { get; private set; } = [];
    public string? ImagePath { get; private set; }
    public string? ImageContentType { get; private set; }
    /// <summary>The game's id on IGDB, found from the title or given by hand to fix a wrong match.</summary>
    public int? IgdbId { get; private set; }
    /// <summary>The game's page on igdb.com.</summary>
    public string? IgdbUrl { get; private set; }
    /// <summary>IGDB's players' rating and the press rating, both out of 100 (not household ratings), with the players' votes.</summary>
    public int? IgdbRating { get; private set; }
    public int? IgdbVotes { get; private set; }
    public int? IgdbCriticRating { get; private set; }
    /// <summary>When IGDB last answered for this game; null = to look up (new, renamed or rematched game).</summary>
    public DateTimeOffset? IgdbCheckedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<VideoGameRating> Ratings => _ratings;
    public bool HasImage => ImagePath is not null;
    /// <summary>In the library: to play, playing, done or dropped.</summary>
    public bool IsOwned => State is "toplay" or "playing" or "done" or "dropped";

    private VideoGame() { }

    /// <summary>A game entering the library to play, wanted or not wanted; suggestions go through <see cref="CreateSuggested"/>.</summary>
    public static VideoGame Create(Guid householdId, string title, string state, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var code = string.IsNullOrWhiteSpace(state) ? "toplay" : state.Trim();
        if (code is not ("toplay" or "wanted" or "notwanted"))
            throw new ArgumentException("État de départ : toplay, wanted, notwanted ou suggested.");
        var game = new VideoGame { Id = Guid.NewGuid(), HouseholdId = householdId, State = code, CreatedAt = now };
        game.Rename(title, now);
        return game;
    }

    /// <summary>A game proposed by the assistant, with its reason, waiting for an answer.</summary>
    public static VideoGame CreateSuggested(Guid householdId, string title, string reason, DateOnly today, DateTimeOffset now)
    {
        var game = Create(householdId, title, "wanted", now);
        game.State = "suggested";
        game.SuggestionReason = Clean(reason, MaxSuggestionLength, "Raison de la suggestion")
            ?? throw new ArgumentException("Une suggestion donne sa raison.");
        game.SuggestedOn = today;
        return game;
    }

    /// <summary>Replaces the card (not the state, nor the play time).</summary>
    public void Update(string title, int? year, string? developer, string? publisher, IEnumerable<string>? platforms,
        IEnumerable<string>? genres, int? minPlayers, int? maxPlayers, IEnumerable<string>? modes, int? pegi, string? description,
        string? notes, DateTimeOffset now)
    {
        if (year is < MinYear or > MaxYear) throw new ArgumentException($"Année : de {MinYear} à {MaxYear}.");
        CheckPlayers(minPlayers, maxPlayers);
        if (pegi is { } age && !PegiAges.Contains(age)) throw new ArgumentException("PEGI : 3, 7, 12, 16 ou 18.");
        Rename(title, now);
        Year = year;
        Developer = Clean(developer, MaxPeopleLength, "Développeur");
        Publisher = Clean(publisher, MaxPeopleLength, "Éditeur");
        PlatformCodes = CleanCodes(platforms, Platforms, "Plateforme");
        Genres = CleanGenres(genres);
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
        ModeCodes = CleanCodes(modes, Modes, "Mode");
        Pegi = pegi;
        Description = Clean(description, MaxDescriptionLength, "Description");
        Notes = Clean(notes, MaxNotesLength, "Notes");
        UpdatedAt = now;
    }

    /// <summary>Free household genres: trimmed, without duplicates (case ignored), 10 at most.</summary>
    public static List<string> CleanGenres(IEnumerable<string>? genres)
    {
        var clean = (genres ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean.Count > MaxGenres) throw new ArgumentException($"Un jeu porte au plus {MaxGenres} genres.");
        if (clean.Any(c => c.Length > MaxGenreLength)) throw new ArgumentException($"Un genre fait au plus {MaxGenreLength} caractères.");
        return clean;
    }

    // States

    /// <summary>« Envie », « Remettre en envie », or accepting a suggestion. A game of the library does not go back to wanted.</summary>
    public void MarkWanted(DateTimeOffset now)
    {
        if (State == "wanted") throw new ArgumentException("Ce jeu est déjà dans les envies.");
        if (IsOwned) throw new ArgumentException("Ce jeu est dans la bibliothèque : il ne repasse pas en envie.");
        ClearMarks();
        State = "wanted";
        UpdatedAt = now;
    }

    /// <summary>« Je l'ai », « Remettre à jouer » : the game is in the library, not started.</summary>
    public void MarkToPlay(DateTimeOffset now)
    {
        if (State == "toplay") throw new ArgumentException("Ce jeu est déjà à jouer.");
        if (State is not ("wanted" or "playing" or "dropped"))
            throw new ArgumentException("Seul un jeu en envie, en cours ou abandonné passe « À jouer ».");
        ClearMarks();
        State = "toplay";
        UpdatedAt = now;
    }

    /// <summary>« Commencer », « Rejouer » : the game is being played. Playing again a finished game starts from 0 %.</summary>
    public void Start(DateTimeOffset now)
    {
        if (State == "playing") throw new ArgumentException("Ce jeu est déjà en cours.");
        if (!IsOwned) throw new ArgumentException("Seul un jeu de la bibliothèque se commence : dis d'abord « Je l'ai ».");
        if (State == "done") Progress = 0;
        else Progress ??= 0;
        ClearMarks();
        State = "playing";
        UpdatedAt = now;
    }

    /// <summary>« Terminé » : progress 100 % and today among the days the game was finished.</summary>
    public void Finish(DateOnly today, DateTimeOffset now)
    {
        if (State is not ("toplay" or "playing" or "dropped")) throw new ArgumentException("Seul un jeu à jouer, en cours ou abandonné se termine.");
        ClearMarks();
        State = "done";
        Progress = 100;
        LastPlayedOn = today;
        if (!FinishedOn.Contains(today) && FinishedOn.Count < MaxFinishedDates) FinishedOn = [.. FinishedOn, today];
        UpdatedAt = now;
    }

    /// <summary>« Abandonné » : left on the way, a game being played; it can be played again.</summary>
    public void Drop(string? reason, DateTimeOffset now)
    {
        if (State != "playing") throw new ArgumentException("Seul un jeu en cours passe « Abandonné ».");
        var why = Clean(reason, MaxReasonLength, "Raison");
        ClearMarks();
        State = "dropped";
        DroppedReason = why;
        UpdatedAt = now;
    }

    /// <summary>« Pas envie » : set aside on purpose; not for a game of the library.</summary>
    public void MarkNotWanted(string? reason, DateTimeOffset now)
    {
        if (IsOwned) throw new ArgumentException("Ce jeu est dans la bibliothèque : il passe « Abandonné », pas « Pas envie ».");
        var why = Clean(reason, MaxReasonLength, "Raison");
        ClearMarks();
        State = "notwanted";
        NotWantedReason = why;
        UpdatedAt = now;
    }

    /// <summary>« Très envie » puts a wanted game first.</summary>
    public void SetVeryWanted(bool veryWanted, DateTimeOffset now)
    {
        if (veryWanted && State != "wanted") throw new ArgumentException("« Très envie » vaut pour un jeu dans les envies.");
        VeryWanted = veryWanted;
        UpdatedAt = now;
    }

    /// <summary>The assistant suggests a game already in the library: only a wanted one.</summary>
    public void Suggest(string reason, DateOnly today, DateTimeOffset now)
    {
        if (State is not ("wanted" or "suggested"))
            throw new ArgumentException("Seul un jeu absent de la bibliothèque et pas écarté se suggère.");
        SuggestionReason = Clean(reason, MaxSuggestionLength, "Raison de la suggestion")
            ?? throw new ArgumentException("Une suggestion donne sa raison.");
        ClearMarks();
        State = "suggested";
        SuggestedOn = today;
        UpdatedAt = now;
    }

    /// <summary>Accepts a pending suggestion: the game goes to « Envie », the reason is kept.</summary>
    public void AcceptSuggestion(DateTimeOffset now)
    {
        if (State != "suggested") throw new ArgumentException("Aucune suggestion en attente pour ce jeu.");
        MarkWanted(now);
    }

    // Play time and progress

    /// <summary>Hours played, progress and last play day, typed by hand; only for a game of the library. The days finished replace
    /// the current ones when given.</summary>
    public void UpdateProgress(decimal? hours, int? progress, DateOnly? lastPlayedOn, IEnumerable<DateOnly>? finishedOn, DateOnly today,
        DateTimeOffset now)
    {
        if (!IsOwned) throw new ArgumentException("Le temps de jeu se note pour un jeu de la bibliothèque.");
        if (hours is < 0 or > MaxHours) throw new ArgumentException($"Temps de jeu : de 0 à {MaxHours:0} heures.");
        if (progress is < 0 or > 100) throw new ArgumentException("Avancement : de 0 à 100 %.");
        if (lastPlayedOn > today) throw new ArgumentException("La dernière partie n'est pas dans le futur.");
        if (finishedOn is not null)
        {
            var days = finishedOn.Distinct().Order().ToList();
            if (days.Count > MaxFinishedDates) throw new ArgumentException($"Au plus {MaxFinishedDates} dates « Terminé le ».");
            if (days.Any(d => d > today)) throw new ArgumentException("Un jeu n'est pas terminé dans le futur.");
            FinishedOn = days;
        }
        HoursPlayed = hours is { } h ? Math.Round(h, 1) : null;
        Progress = progress;
        LastPlayedOn = lastPlayedOn;
        UpdatedAt = now;
    }

    // Household ratings

    /// <summary>
    /// The current rating (0..10, 0 is a rating) and comment of one profile, replacing the previous ones; both empty remove it.
    /// The profile belongs to the household (checked by the caller and by a composite key). Not on a pending suggestion.
    /// </summary>
    public void Rate(Guid memberProfileId, int? rating, string? comment, DateTimeOffset now)
    {
        if (memberProfileId == Guid.Empty) throw new ArgumentException("Profil obligatoire.");
        if (State == "suggested") throw new ArgumentException("Accepte d'abord la suggestion pour noter le jeu.");
        if (rating is < 0 or > 10) throw new ArgumentException("Note : un entier de 0 à 10.");
        var text = Clean(comment, MaxCommentLength, "Commentaire");
        var existing = _ratings.SingleOrDefault(r => r.MemberProfileId == memberProfileId);
        if (rating is null && text is null)
        {
            if (existing is not null) _ratings.Remove(existing);
        }
        else if (existing is null) _ratings.Add(new VideoGameRating(Guid.NewGuid(), HouseholdId, memberProfileId, rating, text));
        else existing.Update(rating, text);
        UpdatedAt = now;
    }

    public int? RatingOf(Guid memberProfileId) => _ratings.SingleOrDefault(r => r.MemberProfileId == memberProfileId)?.Rating;

    /// <summary>The mean of the ratings given (comments alone do not count); null without any.</summary>
    public decimal? Mean
    {
        get
        {
            var values = _ratings.Where(r => r.Rating is not null).Select(r => r.Rating!.Value).ToList();
            return values.Count == 0 ? null : Math.Round((decimal)values.Sum() / values.Count, 1);
        }
    }

    /// <summary>« Aimé de tous » : every profile of the household rated it 7 or more.</summary>
    public bool LovedBy(IReadOnlyCollection<Guid> householdProfileIds) =>
        householdProfileIds.Count > 0 && householdProfileIds.All(id => RatingOf(id) is >= 7);

    /// <summary>Playable with someone else: a coop or versus mode, or a maximum of players above 1.</summary>
    public bool IsMultiplayer => ModeCodes.Any(m => m != "solo") || MaxPlayers > 1;

    // Cover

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

    /// <summary>Codes of a fixed list, in the list's order, without duplicates; an unknown code is refused.</summary>
    private static List<string> CleanCodes(IEnumerable<string>? codes, IReadOnlyDictionary<string, string> allowed, string label)
    {
        var clean = (codes ?? []).Select(c => c?.Trim().ToLowerInvariant() ?? "").Where(c => c.Length > 0).Distinct().ToList();
        var unknown = clean.FirstOrDefault(c => !allowed.ContainsKey(c));
        if (unknown is not null) throw new ArgumentException($"{label} inconnu(e) : {unknown}. Valeurs : {string.Join(", ", allowed.Keys)}.");
        return allowed.Keys.Where(clean.Contains).ToList();
    }

    private void Rename(string title, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Titre obligatoire ({MaxTitleLength} caractères maximum).");
        var clean = title.Trim();
        if (Title is { Length: > 0 } && Title != clean)
        {
            IgdbId = null;
            IgdbUrl = null;
            IgdbRating = null;
            IgdbVotes = null;
            IgdbCriticRating = null;
            IgdbCheckedAt = null;
        }
        Title = clean;
        UpdatedAt = now;
    }

    /// <summary>
    /// Keeps what IGDB answered: its id (null = not found), page, players' and press ratings; the card's empty fields are filled
    /// with IGDB's facts, never replacing a value typed by the user.
    /// </summary>
    public void ApplyIgdb(IgdbFacts facts)
    {
        if (facts.Id is < 1) throw new ArgumentException("Identifiant IGDB invalide.");
        if (facts.Rating is < 0 or > 100 || facts.CriticRating is < 0 or > 100) throw new ArgumentException("Une note IGDB va de 0 à 100.");
        if (facts.Votes is < 0) throw new ArgumentException("Votes IGDB invalides.");
        IgdbId = facts.Id;
        IgdbUrl = facts.Id is null ? null : Truncate(facts.Url, MaxPeopleLength);
        IgdbRating = facts.Rating;
        IgdbVotes = facts.Votes;
        IgdbCriticRating = facts.CriticRating;
        if (facts.Id is null) return;
        if (Year is null && facts.Year is >= MinYear and <= MaxYear) Year = facts.Year;
        Developer ??= Truncate(facts.Developer, MaxPeopleLength);
        Publisher ??= Truncate(facts.Publisher, MaxPeopleLength);
        Description ??= Truncate(facts.Description, MaxDescriptionLength);
        if (Genres.Count == 0)
            Genres = (facts.Genres ?? []).Select(g => Truncate(g, MaxGenreLength)).OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxGenres).ToList();
        if (PlatformCodes.Count == 0) PlatformCodes = KnownCodes(facts.Platforms, Platforms);
        if (ModeCodes.Count == 0) ModeCodes = KnownCodes(facts.Modes, Modes);
        if (MinPlayers is null && MaxPlayers is null && facts.MaxPlayers is >= 1 and <= MaxPlayerCount)
        {
            MinPlayers = facts.MinPlayers is >= 1 and <= MaxPlayerCount && facts.MinPlayers <= facts.MaxPlayers ? facts.MinPlayers : 1;
            MaxPlayers = facts.MaxPlayers;
        }
    }

    /// <summary>IGDB answered: the game is next looked up when ratings are refreshed.</summary>
    public void MarkIgdbChecked(DateTimeOffset now) => IgdbCheckedAt = now;

    /// <summary>Fixes a wrong match by hand: the game is looked up again with this IGDB id.</summary>
    public void MatchIgdb(int igdbId)
    {
        if (igdbId < 1) throw new ArgumentException("Identifiant IGDB invalide.");
        IgdbCheckedAt = null;
        if (IgdbId == igdbId) return;
        IgdbId = igdbId;
        IgdbUrl = null;
        IgdbRating = null;
        IgdbVotes = null;
        IgdbCriticRating = null;
    }

    private static List<string> KnownCodes(IEnumerable<string>? codes, IReadOnlyDictionary<string, string> allowed) =>
        allowed.Keys.Where((codes ?? []).Contains).ToList();

    private static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var value = text.Trim();
        return value.Length <= max ? value : value[..max];
    }

    private void ClearMarks()
    {
        VeryWanted = false;
        DroppedReason = null;
        NotWantedReason = null;
        SuggestedOn = null;
    }

    private static void CheckPlayers(int? min, int? max)
    {
        if (min is not null && (min < 1 || min > MaxPlayerCount) || max is not null && (max < 1 || max > MaxPlayerCount))
            throw new ArgumentException($"Joueurs : de 1 à {MaxPlayerCount}.");
        if (min is { } a && max is { } b && a > b) throw new ArgumentException("Joueurs : le minimum ne dépasse pas le maximum.");
    }
}

/// <summary>The current rating (0..10, optional) and comment of one household profile for a video game.</summary>
public sealed class VideoGameRating
{
    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public int? Rating { get; private set; }
    public string? Comment { get; private set; }

    private VideoGameRating() { }

    internal VideoGameRating(Guid id, Guid householdId, Guid memberProfileId, int? rating, string? comment)
    {
        Id = id;
        HouseholdId = householdId;
        MemberProfileId = memberProfileId;
        Update(rating, comment);
    }

    internal void Update(int? rating, string? comment)
    {
        Rating = rating;
        Comment = comment;
    }
}

/// <summary>What IGDB knows about a game; every field null when it found nothing. Platforms and modes are codes of the fixed lists.</summary>
public sealed record IgdbFacts(int? Id, string? Url, int? Rating, int? Votes, int? CriticRating, int? Year, string? Developer,
    string? Publisher, IReadOnlyList<string>? Genres, IReadOnlyList<string>? Platforms, IReadOnlyList<string>? Modes, int? MinPlayers,
    int? MaxPlayers, string? Description)
{
    public static readonly IgdbFacts NotFound = new(null, null, null, null, null, null, null, null, null, null, null, null, null, null);
}
