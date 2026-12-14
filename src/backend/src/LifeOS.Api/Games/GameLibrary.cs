using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using LifeOS.Api.Files;
using LifeOS.Application.Games;
using LifeOS.Domain.Games;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Games;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Games;

/// <summary>The game card; a duration of a single value has the same minimum and maximum.</summary>
/// <param name="BaseGameId">The base game when this game is an extension; empty = a base game.</param>
public sealed record BoardGameRequest(
    [property: Required, StringLength(BoardGame.MaxNameLength)] string Name,
    [property: Range(1, BoardGame.MaxPlayerCount)] int? MinPlayers = null,
    [property: Range(1, BoardGame.MaxPlayerCount)] int? MaxPlayers = null,
    [property: Range(1, BoardGame.MaxDuration)] int? MinMinutes = null,
    [property: Range(1, BoardGame.MaxDuration)] int? MaxMinutes = null,
    [property: Range(1, BoardGame.MaxAge)] int? MinAge = null,
    [property: Range(BoardGame.MinYear, BoardGame.MaxYear)] int? Year = null,
    [property: StringLength(BoardGame.MaxPeopleLength)] string? Authors = null,
    [property: StringLength(BoardGame.MaxPeopleLength)] string? Publisher = null,
    List<string>? Categories = null,
    [property: StringLength(BoardGame.MaxNotesLength)] string? Notes = null,
    [property: StringLength(BoardGame.MaxDescriptionLength)] string? Description = null,
    Guid? BaseGameId = null);

/// <param name="State">home (default), wanted or notwanted; suggested needs <paramref name="SuggestionReason"/>.</param>
/// <param name="VeryWanted">« Très envie », for a wanted game.</param>
public sealed record BoardGameCreateRequest(
    [property: Required, StringLength(BoardGame.MaxNameLength)] string Name,
    string? State = null,
    Guid? BaseGameId = null,
    [property: Range(1, BoardGame.MaxPlayerCount)] int? MinPlayers = null,
    [property: Range(1, BoardGame.MaxPlayerCount)] int? MaxPlayers = null,
    [property: Range(1, BoardGame.MaxDuration)] int? MinMinutes = null,
    [property: Range(1, BoardGame.MaxDuration)] int? MaxMinutes = null,
    [property: Range(1, BoardGame.MaxAge)] int? MinAge = null,
    [property: Range(BoardGame.MinYear, BoardGame.MaxYear)] int? Year = null,
    [property: StringLength(BoardGame.MaxPeopleLength)] string? Authors = null,
    [property: StringLength(BoardGame.MaxPeopleLength)] string? Publisher = null,
    List<string>? Categories = null,
    [property: StringLength(BoardGame.MaxNotesLength)] string? Notes = null,
    [property: StringLength(BoardGame.MaxDescriptionLength)] string? Description = null,
    bool VeryWanted = false,
    [property: StringLength(BoardGame.MaxSuggestionLength)] string? SuggestionReason = null);

public sealed record BoardGameGoneRequest(DateOnly? Day, [property: StringLength(BoardGame.MaxReasonLength)] string? Reason);

public sealed record BoardGameReasonRequest([property: StringLength(BoardGame.MaxReasonLength)] string? Reason);

public sealed record BoardGameVeryWantedRequest(bool VeryWanted);

public sealed record BoardGameSuggestionRequest([property: Required, StringLength(BoardGame.MaxSuggestionLength)] string Reason);

/// <summary>A profile's current rating; both empty remove it.</summary>
public sealed record BoardGameRatingRequest([property: Range(0, 10)] int? Rating,
    [property: StringLength(BoardGame.MaxCommentLength)] string? Comment);

/// <param name="Bgg">The right BoardGameGeek page (https://boardgamegeek.com/boardgame/13/catan) or its number; empty = look up again.</param>
public sealed record BoardGameBggRequest([property: StringLength(300)] string? Bgg = null);

/// <summary>One profile of the household and what it thinks of the game; rating and comment null = not rated.</summary>
public sealed record BoardGameRatingDto(Guid MemberProfileId, string ProfileName, int? Rating, string? Comment);

/// <summary>BoardGameGeek's users (not the household): average on 10, votes and rank; null = unknown.</summary>
/// <param name="CheckedAt">When BGG last answered; null = to look up.</param>
public sealed record BoardGameBggDto(int? Id, decimal? Rating, int? Votes, int? Rank, DateTimeOffset? CheckedAt, string? Url);

public sealed record BoardGameExtensionDto(Guid Id, string Name, string State, bool VeryWanted, decimal? Mean, bool HasImage);

/// <param name="State">suggested, home, wanted, gone or notwanted.</param>
/// <param name="Ratings">One line per profile of the household, in the household's order.</param>
/// <param name="LovedByAll">« Aimé de tous » : every profile rated it 7 or more.</param>
/// <param name="Extensions">The extensions of a base game, by name.</param>
public sealed record BoardGameDto(
    Guid Id,
    Guid? BaseGameId,
    string? BaseGameName,
    string Name,
    int? MinPlayers,
    int? MaxPlayers,
    int? MinMinutes,
    int? MaxMinutes,
    int? MinAge,
    int? Year,
    string? Authors,
    string? Publisher,
    List<string> Categories,
    string? Description,
    string? Notes,
    string State,
    bool VeryWanted,
    DateOnly? GoneOn,
    string? GoneReason,
    string? NotWantedReason,
    DateOnly? SuggestedOn,
    string? SuggestionReason,
    bool HasImage,
    decimal? Mean,
    bool LovedByAll,
    List<BoardGameRatingDto> Ratings,
    List<BoardGameExtensionDto> Extensions,
    BoardGameBggDto Bgg,
    DateTimeOffset UpdatedAt);

/// <summary>
/// The household's board game library (ADR 0029), shared by the endpoints and the assistant tools; rules in
/// <see cref="BoardGame"/>. A null result means "not in this household".
/// </summary>
public sealed class GameLibrary(LifeOSDbContext db, GameImageStorage images, IRemoteImageSource remoteImages, IBoardGameGeekSource bgg,
    TimeProvider clock, ILogger<GameLibrary> logger)
{
    public static readonly string[] SearchStates = ["home", "wanted", "suggested", "gone", "notwanted", "any"];

    /// <summary>
    /// The games of one state (home by default; any = every game): base games of that state, and extensions whose state differs
    /// from their base game's (the others are on their base game). Text over name, authors, categories and extension names,
    /// ignoring case and accents, every word found; playable at <paramref name="players"/>; lasting at most
    /// <paramref name="maxMinutes"/>; from <paramref name="age"/> years or younger; with a category; loved by every profile.
    /// Very wanted first, then by name.
    /// </summary>
    public async Task<List<BoardGameDto>> SearchAsync(Guid householdId, string? state, string? query, int? players, int? maxMinutes,
        int? age, string? category, bool loved, CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(state) ? "home" : state.Trim();
        if (!SearchStates.Contains(code)) throw new ArgumentException("État : home, wanted, suggested, gone, notwanted ou any.");
        var games = await db.BoardGames.Where(g => g.HouseholdId == householdId).ToListAsync(ct);
        var profiles = await ProfilesAsync(householdId, ct);
        var byId = games.ToDictionary(g => g.Id);
        var extensions = games.Where(g => g.BaseGameId is not null).ToLookup(g => g.BaseGameId!.Value);
        var words = Normalize(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var ids = profiles.Select(p => p.Id).ToList();
        return games
            .Where(g => code == "any" || g.State == code && (g.BaseGameId is not { } b || !byId.TryGetValue(b, out var bg) || bg.State != code))
            .Where(g =>
            {
                if (words.Length == 0) return true;
                var text = Normalize(string.Join(' ', [g.Name, g.Authors ?? "", .. g.Categories, .. extensions[g.Id].Select(e => e.Name)]));
                return words.All(text.Contains);
            })
            .Where(g => players is not { } n || PlayableAt(g, n))
            .Where(g => maxMinutes is not { } m || (g.MaxMinutes ?? g.MinMinutes) is { } d && d <= m)
            .Where(g => age is not { } a || g.MinAge is { } min && min <= a)
            .Where(g => string.IsNullOrWhiteSpace(category) || g.Categories.Contains(category.Trim(), StringComparer.OrdinalIgnoreCase))
            .Where(g => !loved || g.LovedBy(ids))
            .OrderByDescending(g => g.VeryWanted).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => Dto(g, byId, extensions, profiles)).ToList();
    }

    /// <summary>Playable at <paramref name="players"/>; 6 means « 6 et plus ». An unknown player count matches nothing.</summary>
    public static bool PlayableAt(BoardGame game, int players)
    {
        if (game.MinPlayers is null && game.MaxPlayers is null) return false;
        if (game.MinPlayers is { } min && min > players) return false;
        if (players >= 6) return game.MaxPlayers is null || game.MaxPlayers >= 6;
        return game.MaxPlayers is not { } max || max >= players;
    }

    public async Task<BoardGameDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct) =>
        await FindAsync(householdId, id, ct) is { } game ? await DtoAsync(game, ct) : null;

    /// <summary>The categories already used by the household's games, in alphabetical order.</summary>
    public async Task<List<string>> CategoriesAsync(Guid householdId, CancellationToken ct) =>
        (await db.BoardGames.Where(g => g.HouseholdId == householdId).Select(g => g.Categories).ToListAsync(ct))
            .SelectMany(c => c).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Adds a game (or an extension) and looks it up on BoardGameGeek, which never fails the creation.</summary>
    public async Task<BoardGameDto> CreateAsync(Guid householdId, BoardGameCreateRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var code = string.IsNullOrWhiteSpace(r.State) ? "home" : r.State.Trim();
        var game = code == "suggested"
            ? BoardGame.CreateSuggested(householdId, r.Name, r.SuggestionReason ?? "", GamesClock.Today(clock), now)
            : BoardGame.Create(householdId, r.Name, code, now);
        game.Update(r.Name, r.MinPlayers, r.MaxPlayers, r.MinMinutes, r.MaxMinutes, r.MinAge, r.Year, r.Authors, r.Publisher,
            r.Categories, r.Description, r.Notes, now);
        if (r.BaseGameId is { } baseId) game.AttachTo(await BaseGameAsync(householdId, baseId, ct), now);
        if (r.VeryWanted) game.SetVeryWanted(true, now);
        db.BoardGames.Add(game);
        await db.SaveChangesAsync(ct);
        await TryLookUpBggAsync(game, ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Replaces the card; a new name is looked up again on BoardGameGeek. A base game with extensions stays a base game.</summary>
    public async Task<BoardGameDto?> UpdateAsync(Guid householdId, Guid id, BoardGameRequest r, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        var now = clock.GetUtcNow();
        game.Update(r.Name, r.MinPlayers, r.MaxPlayers, r.MinMinutes, r.MaxMinutes, r.MinAge, r.Year, r.Authors, r.Publisher,
            r.Categories, r.Description, r.Notes, now);
        if (r.BaseGameId != game.BaseGameId)
        {
            if (r.BaseGameId is { } baseId && await db.BoardGames.AnyAsync(g => g.HouseholdId == householdId && g.BaseGameId == game.Id, ct))
                throw new ArgumentException("Ce jeu a des extensions : il reste un jeu de base.");
            game.AttachTo(r.BaseGameId is { } b ? await BaseGameAsync(householdId, b, ct) : null, now);
        }
        await db.SaveChangesAsync(ct);
        if (game.BggCheckedAt is null && game.BggId is null) await TryLookUpBggAsync(game, ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Deletes the game, its extensions (a base game) and their boxes.</summary>
    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return false;
        var extensions = await db.BoardGames.Where(g => g.HouseholdId == householdId && g.BaseGameId == id).ToListAsync(ct);
        var paths = extensions.Append(game).Select(g => g.ImagePath).ToList();
        db.BoardGames.RemoveRange(extensions);
        await db.SaveChangesAsync(ct);
        db.BoardGames.Remove(game);
        await db.SaveChangesAsync(ct);
        foreach (var path in paths) images.DeleteQuietly(path, e => logger.LogError(e, "Unable to remove deleted game box"));
        return true;
    }

    // States

    public Task<BoardGameDto?> MarkHomeAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkHome(clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> MarkWantedAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkWanted(clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> MarkGoneAsync(Guid householdId, Guid id, BoardGameGoneRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkGone(r.Day, r.Reason, GamesClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> MarkNotWantedAsync(Guid householdId, Guid id, string? reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkNotWanted(reason, clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> SetVeryWantedAsync(Guid householdId, Guid id, bool veryWanted, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.SetVeryWanted(veryWanted, clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> SuggestAsync(Guid householdId, Guid id, string reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.Suggest(reason, GamesClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<BoardGameDto?> AcceptSuggestionAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.AcceptSuggestion(clock.GetUtcNow()), ct);

    // Household ratings

    /// <summary>The current rating and comment of a profile of the household; both empty remove it.</summary>
    public async Task<BoardGameDto?> RateAsync(Guid householdId, Guid id, Guid profileId, int? rating, string? comment, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        if (!await db.MemberProfiles.AnyAsync(p => p.Id == profileId && p.HouseholdId == householdId, ct))
            throw new ArgumentException("Profil introuvable dans ton foyer.");
        game.Rate(profileId, rating, comment, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    // BoardGameGeek (ADR 0029)

    /// <summary>Asks BoardGameGeek again now, optionally with the right page (or number) when the game was matched with another.</summary>
    public async Task<BoardGameDto?> RefreshBggAsync(Guid householdId, Guid id, string? page, CancellationToken ct)
    {
        if (!bgg.Enabled)
            throw new ArgumentException("La note BoardGameGeek n'est pas configurée : ajoute le jeton BGG sur le serveur.");
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        int? bggId = string.IsNullOrWhiteSpace(page) ? null : ParseBggId(page);
        BggAnswer answer;
        try { answer = await bgg.LookupAsync(new BggQuery(game.Name, game.IsExtension, bggId ?? game.BggId), ct); }
        catch (Exception e) when (!ct.IsCancellationRequested && e is not ArgumentException)
        {
            logger.LogWarning(e, "BoardGameGeek n'a pas répondu pour le jeu {GameId}.", game.Id);
            throw new ArgumentException("BoardGameGeek n'a pas répondu ; réessaie plus tard.");
        }
        if (bggId is not null && answer.Facts.Id is null) throw new ArgumentException("BoardGameGeek ne connaît pas ce jeu.");
        if (bggId is { } matched) game.MatchBgg(matched);
        await ApplyAsync(game, answer, ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>« https://boardgamegeek.com/boardgame/13/catan », « boardgameexpansion/2807 » or « 13 ».</summary>
    public static int ParseBggId(string page)
    {
        var text = page.Trim();
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0) return id;
        var match = Regex.Match(text, @"^(https?://)?(www\.)?boardgamegeek\.com/(boardgame|boardgameexpansion|thing)/(\d+)(/|\?|#|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        if (match.Success && int.TryParse(match.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0) return id;
        throw new ArgumentException("Colle l'adresse de la page du jeu sur boardgamegeek.com ou son numéro.");
    }

    /// <summary>
    /// For the background refresh: games of every household never looked up (BGG was down, or the game was renamed) first,
    /// then those checked more than <paramref name="staleAfter"/> ago, <paramref name="max"/> at most.
    /// </summary>
    public async Task<int> RefreshDueBggAsync(int max, TimeSpan staleAfter, CancellationToken ct)
    {
        if (!bgg.Enabled) return 0;
        var stale = clock.GetUtcNow() - staleAfter;
        var games = await db.BoardGames.Where(g => g.BggCheckedAt == null || g.BggCheckedAt < stale)
            .OrderBy(g => g.BggCheckedAt != null).ThenBy(g => g.BggCheckedAt).ThenBy(g => g.CreatedAt).Take(max).ToListAsync(ct);
        foreach (var game in games) await TryLookUpBggAsync(game, ct);
        return games.Count;
    }

    /// <summary>Never fails the action that triggered it: a lookup that goes wrong is logged and retried by the background refresh.</summary>
    private async Task TryLookUpBggAsync(BoardGame game, CancellationToken ct)
    {
        if (!bgg.Enabled) return;
        try { await ApplyAsync(game, await bgg.LookupAsync(new BggQuery(game.Name, game.IsExtension, game.BggId), ct), ct); }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Note BoardGameGeek non récupérée pour le jeu {GameId}.", game.Id);
        }
    }

    /// <summary>Keeps BGG's answer, fills the card's empty fields, and stores BGG's box when the game has none.</summary>
    private async Task ApplyAsync(BoardGame game, BggAnswer answer, CancellationToken ct)
    {
        game.ApplyBgg(answer.Facts);
        game.MarkBggChecked(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        if (game.HasImage || answer.ImageUrl is not { } url) return;
        try
        {
            var image = await remoteImages.DownloadAsync(url, ct);
            using var content = new MemoryStream(image.Bytes);
            await images.ReplaceImageAsync(content, image.Bytes.Length, image.ContentType, null,
                stored => game.SetImage(stored.FileName, stored.ContentType), () => db.SaveChangesAsync(ct), logger, ct);
        }
        catch (Exception e) when (e is ArgumentException or HttpRequestException or IOException
            || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(e, "Boîte BoardGameGeek non récupérée pour le jeu {GameId}.", game.Id);
        }
    }

    // Box

    public async Task<(string? Path, string? ContentType)> ImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var image = await db.BoardGames.Where(g => g.Id == id && g.HouseholdId == householdId)
            .Select(g => new { g.ImagePath, g.ImageContentType }).SingleOrDefaultAsync(ct);
        return (image?.ImagePath, image?.ImageContentType);
    }

    public async Task<BoardGameDto?> ReplaceImageAsync(Guid householdId, Guid id, Stream content, long length, string? contentType, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        await images.ReplaceImageAsync(content, length, contentType, game.ImagePath,
            stored => game.SetImage(stored.FileName, stored.ContentType), () => db.SaveChangesAsync(ct), logger, ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Downloads a box found by the assistant, then stores it like an upload.</summary>
    public async Task<BoardGameDto?> ReplaceImageFromUrlAsync(Guid householdId, Guid id, string url, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is null) return null;
        var image = await remoteImages.DownloadAsync(url, ct);
        using var content = new MemoryStream(image.Bytes);
        return await ReplaceImageAsync(householdId, id, content, image.Bytes.Length, image.ContentType, ct);
    }

    public async Task<BoardGameDto?> RemoveImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        var oldPath = game.ImagePath;
        game.RemoveImage();
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(oldPath, e => logger.LogError(e, "Unable to remove game box"));
        return await DtoAsync(game, ct);
    }

    /// <summary>Lower case, without accents, punctuation as spaces.</summary>
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return builder.ToString();
    }

    private sealed record Profile(Guid Id, string Name);

    private Task<List<Profile>> ProfilesAsync(Guid householdId, CancellationToken ct) =>
        db.MemberProfiles.Where(p => p.HouseholdId == householdId).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Select(p => new Profile(p.Id, p.DisplayName)).ToListAsync(ct);

    private async Task<BoardGame> BaseGameAsync(Guid householdId, Guid baseId, CancellationToken ct) =>
        await FindAsync(householdId, baseId, ct) ?? throw new ArgumentException("Jeu de base introuvable dans ton foyer.");

    private async Task<BoardGameDto> DtoAsync(BoardGame game, CancellationToken ct)
    {
        var related = await db.BoardGames.Where(g => g.HouseholdId == game.HouseholdId
            && (g.BaseGameId == game.Id || g.Id == game.BaseGameId)).ToListAsync(ct);
        var byId = related.Append(game).DistinctBy(g => g.Id).ToDictionary(g => g.Id);
        return Dto(game, byId, related.Where(g => g.BaseGameId is not null).ToLookup(g => g.BaseGameId!.Value),
            await ProfilesAsync(game.HouseholdId, ct));
    }

    private static BoardGameDto Dto(BoardGame g, IReadOnlyDictionary<Guid, BoardGame> byId, ILookup<Guid, BoardGame> extensions,
        List<Profile> profiles)
    {
        var ratings = profiles.Select(p => g.Ratings.SingleOrDefault(r => r.MemberProfileId == p.Id) is { } r
            ? new BoardGameRatingDto(p.Id, p.Name, r.Rating, r.Comment)
            : new BoardGameRatingDto(p.Id, p.Name, null, null)).ToList();
        var page = g.BggId is { } bggId ? $"https://boardgamegeek.com/{(g.IsExtension ? "boardgameexpansion" : "boardgame")}/{bggId}" : null;
        return new BoardGameDto(g.Id, g.BaseGameId, g.BaseGameId is { } b && byId.TryGetValue(b, out var baseGame) ? baseGame.Name : null,
            g.Name, g.MinPlayers, g.MaxPlayers, g.MinMinutes, g.MaxMinutes, g.MinAge, g.Year, g.Authors, g.Publisher, g.Categories.ToList(),
            g.Description, g.Notes, g.State, g.VeryWanted, g.GoneOn, g.GoneReason, g.NotWantedReason, g.SuggestedOn, g.SuggestionReason, g.HasImage,
            g.Mean, g.LovedBy(profiles.Select(p => p.Id).ToList()), ratings,
            extensions[g.Id].OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(e => new BoardGameExtensionDto(e.Id, e.Name, e.State, e.VeryWanted, e.Mean, e.HasImage)).ToList(),
            new BoardGameBggDto(g.BggId, g.BggRating, g.BggVotes, g.BggRank, g.BggCheckedAt, page), g.UpdatedAt);
    }

    private async Task<BoardGameDto?> ChangeAsync(Guid householdId, Guid id, Action<BoardGame> change, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        change(game);
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    private Task<BoardGame?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.BoardGames.SingleOrDefaultAsync(g => g.Id == id && g.HouseholdId == householdId, ct);
}
