using LifeOS.Domain.Common;

namespace LifeOS.Domain.Games;

/// <summary>
/// A board game of the household's library (ADR 0029), or an extension of one of its games. Its state is chosen directly
/// (nothing computes it): suggested by the assistant, at home, wanted, no longer at home or not wanted. Every profile of
/// the household gives it one current rating out of 10 and a comment, replaced when the opinion changes.
/// </summary>
public sealed class BoardGame : Entity
{
    public const int MaxNameLength = 200;
    public const int MaxNotesLength = 4000;
    public const int MaxDescriptionLength = 4000;
    public const int MaxPeopleLength = 300;
    public const int MaxCategories = 10;
    public const int MaxCategoryLength = 40;
    public const int MaxReasonLength = 300;
    public const int MaxSuggestionLength = 600;
    public const int MaxCommentLength = 1000;
    public const int MaxPlayerCount = 99;
    public const int MaxDuration = 1440;
    public const int MaxAge = 99;
    public const int MinYear = 1800;
    public const int MaxYear = 2100;

    public static readonly IReadOnlyDictionary<string, string> States = new Dictionary<string, string>
    {
        ["suggested"] = "Suggéré",
        ["home"] = "À la maison",
        ["wanted"] = "Envie",
        ["gone"] = "Plus à la maison",
        ["notwanted"] = "Pas envie",
    };

    private readonly List<GameRating> _ratings = [];

    public Guid HouseholdId { get; private set; }
    /// <summary>The base game when this game is an extension; an extension has no extension.</summary>
    public Guid? BaseGameId { get; private set; }
    public string Name { get; private set; } = "";
    public int? MinPlayers { get; private set; }
    public int? MaxPlayers { get; private set; }
    public int? MinMinutes { get; private set; }
    public int? MaxMinutes { get; private set; }
    public int? MinAge { get; private set; }
    public int? Year { get; private set; }
    public string? Authors { get; private set; }
    public string? Publisher { get; private set; }
    public List<string> Categories { get; private set; } = [];
    /// <summary>What the game is about (its theme and how it plays), apart from the household's notes.</summary>
    public string? Description { get; private set; }
    public string? Notes { get; private set; }
    /// <summary>suggested, home, wanted, gone or notwanted.</summary>
    public string State { get; private set; } = "home";
    /// <summary>« Très envie » : a wanted game shown first.</summary>
    public bool VeryWanted { get; private set; }
    public DateOnly? GoneOn { get; private set; }
    public string? GoneReason { get; private set; }
    public string? NotWantedReason { get; private set; }
    /// <summary>The day the assistant suggested the game, while the suggestion waits for an answer.</summary>
    public DateOnly? SuggestedOn { get; private set; }
    /// <summary>Why the assistant suggested it; kept once the suggestion is accepted.</summary>
    public string? SuggestionReason { get; private set; }
    public string? ImagePath { get; private set; }
    public string? ImageContentType { get; private set; }
    /// <summary>The game's id on BoardGameGeek, found from the name or given by hand to fix a wrong match.</summary>
    public int? BggId { get; private set; }
    /// <summary>Average rating of BGG's users on 10 (not a household rating), its votes and BGG's board game rank.</summary>
    public decimal? BggRating { get; private set; }
    public int? BggVotes { get; private set; }
    public int? BggRank { get; private set; }
    /// <summary>When BGG last answered for this game; null = to look up (new, renamed or rematched game).</summary>
    public DateTimeOffset? BggCheckedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<GameRating> Ratings => _ratings;
    public bool IsExtension => BaseGameId is not null;
    public bool HasImage => ImagePath is not null;

    private BoardGame() { }

    /// <summary>A game entering the library at home, wanted or not wanted; suggestions go through <see cref="Suggest"/>.</summary>
    public static BoardGame Create(Guid householdId, string name, string state, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var code = string.IsNullOrWhiteSpace(state) ? "home" : state.Trim();
        if (code is not ("home" or "wanted" or "notwanted"))
            throw new ArgumentException("État de départ : home, wanted, notwanted ou suggested.");
        var game = new BoardGame { Id = Guid.NewGuid(), HouseholdId = householdId, State = code, CreatedAt = now };
        game.Rename(name, now);
        return game;
    }

    /// <summary>A game proposed by the assistant, with its reason, waiting for an answer.</summary>
    public static BoardGame CreateSuggested(Guid householdId, string name, string reason, DateOnly today, DateTimeOffset now)
    {
        var game = Create(householdId, name, "wanted", now);
        game.State = "suggested";
        game.SuggestionReason = Clean(reason, MaxSuggestionLength, "Raison de la suggestion")
            ?? throw new ArgumentException("Une suggestion donne sa raison.");
        game.SuggestedOn = today;
        return game;
    }

    /// <summary>Replaces the card. A new name forgets the BoardGameGeek match.</summary>
    public void Update(string name, int? minPlayers, int? maxPlayers, int? minMinutes, int? maxMinutes, int? minAge, int? year,
        string? authors, string? publisher, IEnumerable<string>? categories, string? description, string? notes, DateTimeOffset now)
    {
        CheckRange(minPlayers, maxPlayers, 1, MaxPlayerCount, "Joueurs");
        CheckRange(minMinutes, maxMinutes, 1, MaxDuration, "Durée en minutes");
        if (minAge is < 1 or > MaxAge) throw new ArgumentException($"Âge minimum : de 1 à {MaxAge} ans.");
        if (year is < MinYear or > MaxYear) throw new ArgumentException($"Année : de {MinYear} à {MaxYear}.");
        Rename(name, now);
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
        MinMinutes = minMinutes;
        MaxMinutes = maxMinutes;
        MinAge = minAge;
        Year = year;
        Authors = Clean(authors, MaxPeopleLength, "Auteurs");
        Publisher = Clean(publisher, MaxPeopleLength, "Éditeur");
        Categories = CleanCategories(categories);
        Description = Clean(description, MaxDescriptionLength, "Description");
        Notes = Clean(notes, MaxNotesLength, "Notes");
        UpdatedAt = now;
    }

    /// <summary>Free household categories: trimmed, without duplicates (case ignored), 10 at most.</summary>
    public static List<string> CleanCategories(IEnumerable<string>? categories)
    {
        var clean = (categories ?? []).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean.Count > MaxCategories) throw new ArgumentException($"Un jeu porte au plus {MaxCategories} catégories.");
        if (clean.Any(c => c.Length > MaxCategoryLength))
            throw new ArgumentException($"Une catégorie fait au plus {MaxCategoryLength} caractères.");
        return clean;
    }

    // Extensions

    /// <summary>Ties the game to its base game (or unties it with null). The base game belongs to the same household and is
    /// not itself an extension; that and the absence of extensions under this game are checked by the caller.</summary>
    public void AttachTo(BoardGame? baseGame, DateTimeOffset now)
    {
        if (baseGame is not null)
        {
            if (baseGame.HouseholdId != HouseholdId) throw new ArgumentException("Jeu de base introuvable dans ton foyer.");
            if (baseGame.Id == Id) throw new ArgumentException("Un jeu n'est pas une extension de lui-même.");
            if (baseGame.IsExtension) throw new ArgumentException("Une extension n'a pas d'extension : choisis le jeu de base.");
        }
        BaseGameId = baseGame?.Id;
        UpdatedAt = now;
    }

    // States

    /// <summary>« Je l'ai », « Remettre à la maison » : the game is at home.</summary>
    public void MarkHome(DateTimeOffset now)
    {
        if (State == "home") throw new ArgumentException("Ce jeu est déjà à la maison.");
        ClearMarks();
        State = "home";
        UpdatedAt = now;
    }

    /// <summary>« Envie », « Remettre en envie », or accepting a suggestion.</summary>
    public void MarkWanted(DateTimeOffset now)
    {
        if (State == "wanted") throw new ArgumentException("Ce jeu est déjà dans les envies.");
        if (State == "home") throw new ArgumentException("Ce jeu est à la maison : il passe d'abord « Plus à la maison ».");
        ClearMarks();
        State = "wanted";
        UpdatedAt = now;
    }

    /// <summary>Sold, given or lost: only a game at home; it keeps its ratings.</summary>
    public void MarkGone(DateOnly? day, string? reason, DateOnly today, DateTimeOffset now)
    {
        if (State != "home") throw new ArgumentException("Seul un jeu à la maison passe « Plus à la maison ».");
        if (day > today) throw new ArgumentException("Un jeu ne quitte pas la maison dans le futur.");
        var why = Clean(reason, MaxReasonLength, "Raison");
        ClearMarks();
        State = "gone";
        GoneOn = day;
        GoneReason = why;
        UpdatedAt = now;
    }

    /// <summary>« Pas envie » : set aside on purpose; not for a game at home.</summary>
    public void MarkNotWanted(string? reason, DateTimeOffset now)
    {
        if (State == "home") throw new ArgumentException("Un jeu à la maison passe « Plus à la maison », pas « Pas envie ».");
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

    /// <summary>The assistant suggests a game already in the library: only a wanted one (a game at home, gone or not wanted is not).</summary>
    public void Suggest(string reason, DateOnly today, DateTimeOffset now)
    {
        if (State is not ("wanted" or "suggested"))
            throw new ArgumentException("Seul un jeu absent de la maison et pas écarté se suggère.");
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
        else if (existing is null) _ratings.Add(new GameRating(Guid.NewGuid(), HouseholdId, memberProfileId, rating, text));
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

    // Box image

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

    // BoardGameGeek (ADR 0029)

    /// <summary>
    /// Keeps what BoardGameGeek answered: its id (null = not found), its users' average rating and votes, its rank; the card's
    /// empty fields are filled with BGG's facts, never replacing a value typed by the user.
    /// </summary>
    public void ApplyBgg(BggFacts facts)
    {
        if (facts.Id is < 1) throw new ArgumentException("Identifiant BoardGameGeek invalide.");
        if (facts.Rating is < 0 or > 10) throw new ArgumentException("Une note BoardGameGeek va de 0 à 10.");
        if (facts.Votes is < 0 || facts.Rank is < 1) throw new ArgumentException("Votes ou rang BoardGameGeek invalides.");
        BggId = facts.Id;
        BggRating = facts.Rating is { } r ? Math.Round(r, 1) : null;
        BggVotes = facts.Votes;
        BggRank = facts.Rank;
        if (facts.Id is null) return;
        if (MinPlayers is null && MaxPlayers is null && Valid(facts.MinPlayers, facts.MaxPlayers, MaxPlayerCount))
        {
            MinPlayers = facts.MinPlayers;
            MaxPlayers = facts.MaxPlayers;
        }
        if (MinMinutes is null && MaxMinutes is null && Valid(facts.MinMinutes, facts.MaxMinutes, MaxDuration))
        {
            MinMinutes = facts.MinMinutes;
            MaxMinutes = facts.MaxMinutes;
        }
        if (MinAge is null && facts.MinAge is >= 1 and <= MaxAge) MinAge = facts.MinAge;
        if (Year is null && facts.Year is >= MinYear and <= MaxYear) Year = facts.Year;
        if (Authors is null) Authors = Truncate(facts.Authors, MaxPeopleLength);
        if (Publisher is null) Publisher = Truncate(facts.Publisher, MaxPeopleLength);
    }

    /// <summary>BoardGameGeek answered: the game is next looked up when ratings are refreshed.</summary>
    public void MarkBggChecked(DateTimeOffset now) => BggCheckedAt = now;

    /// <summary>Fixes a wrong match by hand: the game is looked up again with this BGG id.</summary>
    public void MatchBgg(int bggId)
    {
        if (bggId < 1) throw new ArgumentException("Identifiant BoardGameGeek invalide.");
        BggCheckedAt = null;
        if (BggId == bggId) return;
        BggId = bggId;
        BggRating = null;
        BggVotes = null;
        BggRank = null;
    }

    internal static string? Clean(string? text, int max, string label)
    {
        var value = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (value?.Length > max) throw new ArgumentException($"{label} : {max} caractères maximum.");
        return value;
    }

    private void Rename(string name, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
            throw new ArgumentException($"Nom obligatoire ({MaxNameLength} caractères maximum).");
        var clean = name.Trim();
        if (Name.Length > 0 && Name != clean)
        {
            BggId = null;
            BggRating = null;
            BggVotes = null;
            BggRank = null;
            BggCheckedAt = null;
        }
        Name = clean;
        UpdatedAt = now;
    }

    private void ClearMarks()
    {
        VeryWanted = false;
        GoneOn = null;
        GoneReason = null;
        NotWantedReason = null;
        SuggestedOn = null;
    }

    private static void CheckRange(int? min, int? max, int low, int high, string label)
    {
        if (min is not null && (min < low || min > high) || max is not null && (max < low || max > high))
            throw new ArgumentException($"{label} : de {low} à {high}.");
        if (min is { } a && max is { } b && a > b) throw new ArgumentException($"{label} : le minimum ne dépasse pas le maximum.");
    }

    /// <summary>A range from BGG worth keeping: at least one bound, both within 1..high, the minimum not above the maximum.</summary>
    private static bool Valid(int? min, int? max, int high)
    {
        if (min is null && max is null) return false;
        if (min is < 1 || min > high || max is < 1 || max > high) return false;
        return !(min is { } a && max is { } b && a > b);
    }

    private static string? Truncate(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var value = text.Trim();
        return value.Length <= max ? value : value[..max];
    }
}

/// <summary>What BoardGameGeek knows about a game; every field null when it found nothing.</summary>
public sealed record BggFacts(int? Id, decimal? Rating, int? Votes, int? Rank, int? MinPlayers, int? MaxPlayers, int? MinMinutes,
    int? MaxMinutes, int? MinAge, int? Year, string? Authors, string? Publisher)
{
    public static readonly BggFacts NotFound = new(null, null, null, null, null, null, null, null, null, null, null, null);
}

/// <summary>The current rating (0..10, optional) and comment of one household profile for a game.</summary>
public sealed class GameRating
{
    public Guid Id { get; private set; }
    public Guid HouseholdId { get; private set; }
    public Guid MemberProfileId { get; private set; }
    public int? Rating { get; private set; }
    public string? Comment { get; private set; }

    private GameRating() { }

    internal GameRating(Guid id, Guid householdId, Guid memberProfileId, int? rating, string? comment)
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
