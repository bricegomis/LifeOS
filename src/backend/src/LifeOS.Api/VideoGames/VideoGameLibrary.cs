using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using LifeOS.Api.Files;
using LifeOS.Application.VideoGames;
using LifeOS.Domain.VideoGames;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.VideoGames;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.VideoGames;

/// <summary>The game card. Platforms and modes are codes of the fixed lists; genres are free household tags.</summary>
public sealed record VideoGameRequest(
    [property: Required, StringLength(VideoGame.MaxTitleLength)] string Title,
    [property: Range(VideoGame.MinYear, VideoGame.MaxYear)] int? Year = null,
    [property: StringLength(VideoGame.MaxPeopleLength)] string? Developer = null,
    [property: StringLength(VideoGame.MaxPeopleLength)] string? Publisher = null,
    List<string>? Platforms = null,
    List<string>? Genres = null,
    [property: Range(1, VideoGame.MaxPlayerCount)] int? MinPlayers = null,
    [property: Range(1, VideoGame.MaxPlayerCount)] int? MaxPlayers = null,
    List<string>? Modes = null,
    int? Pegi = null,
    [property: StringLength(VideoGame.MaxDescriptionLength)] string? Description = null,
    [property: StringLength(VideoGame.MaxNotesLength)] string? Notes = null);

/// <param name="State">toplay (default), wanted or notwanted; suggested needs <paramref name="SuggestionReason"/>.</param>
/// <param name="VeryWanted">« Très envie », for a wanted game.</param>
public sealed record VideoGameCreateRequest(
    [property: Required, StringLength(VideoGame.MaxTitleLength)] string Title,
    string? State = null,
    [property: Range(VideoGame.MinYear, VideoGame.MaxYear)] int? Year = null,
    [property: StringLength(VideoGame.MaxPeopleLength)] string? Developer = null,
    [property: StringLength(VideoGame.MaxPeopleLength)] string? Publisher = null,
    List<string>? Platforms = null,
    List<string>? Genres = null,
    [property: Range(1, VideoGame.MaxPlayerCount)] int? MinPlayers = null,
    [property: Range(1, VideoGame.MaxPlayerCount)] int? MaxPlayers = null,
    List<string>? Modes = null,
    int? Pegi = null,
    [property: StringLength(VideoGame.MaxDescriptionLength)] string? Description = null,
    [property: StringLength(VideoGame.MaxNotesLength)] string? Notes = null,
    bool VeryWanted = false,
    [property: StringLength(VideoGame.MaxSuggestionLength)] string? SuggestionReason = null);

public sealed record VideoGameReasonRequest([property: StringLength(VideoGame.MaxReasonLength)] string? Reason);

public sealed record VideoGameVeryWantedRequest(bool VeryWanted);

public sealed record VideoGameSuggestionRequest([property: Required, StringLength(VideoGame.MaxSuggestionLength)] string Reason);

/// <summary>Hours, progress and last play day typed by hand; <paramref name="FinishedOn"/> replaces the finished days when given.</summary>
public sealed record VideoGameProgressRequest(
    [property: Range(0, 99999)] decimal? Hours,
    [property: Range(0, 100)] int? Progress,
    DateOnly? LastPlayedOn,
    List<DateOnly>? FinishedOn = null);

/// <summary>A profile's current rating; both empty remove it.</summary>
public sealed record VideoGameRatingRequest([property: Range(0, 10)] int? Rating,
    [property: StringLength(VideoGame.MaxCommentLength)] string? Comment);

/// <summary>One profile of the household and what it thinks of the game; rating and comment null = not rated.</summary>
public sealed record VideoGameRatingDto(Guid MemberProfileId, string ProfileName, int? Rating, string? Comment);

/// <param name="State">suggested, wanted, toplay, playing, done, dropped or notwanted.</param>
/// <param name="Platforms">Codes of the fixed list (pc, switch, ps5…), in its order.</param>
/// <param name="Modes">Codes of the fixed list (solo, coop-local…), in its order.</param>
/// <param name="Ratings">One line per profile of the household, in the household's order.</param>
/// <param name="LovedByAll">« Aimé de tous » : every profile rated it 7 or more.</param>
public sealed record VideoGameDto(
    Guid Id,
    string Title,
    int? Year,
    string? Developer,
    string? Publisher,
    List<string> Platforms,
    List<string> Genres,
    int? MinPlayers,
    int? MaxPlayers,
    List<string> Modes,
    int? Pegi,
    string? Description,
    string? Notes,
    string State,
    bool VeryWanted,
    string? DroppedReason,
    string? NotWantedReason,
    DateOnly? SuggestedOn,
    string? SuggestionReason,
    decimal? HoursPlayed,
    int? Progress,
    DateOnly? LastPlayedOn,
    List<DateOnly> FinishedOn,
    bool HasImage,
    decimal? Mean,
    bool LovedByAll,
    List<VideoGameRatingDto> Ratings,
    DateTimeOffset UpdatedAt);

/// <summary>
/// The household's video game library (ADR 0042), shared by the endpoints and the assistant tools; rules in
/// <see cref="VideoGame"/>. A null result means "not in this household".
/// </summary>
public sealed class VideoGameLibrary(LifeOSDbContext db, VideoGameImageStorage images, IRemoteImageSource remoteImages, TimeProvider clock,
    ILogger<VideoGameLibrary> logger)
{
    public static readonly string[] SearchStates = ["toplay", "playing", "wanted", "suggested", "done", "dropped", "notwanted", "any"];

    /// <summary>
    /// The games of one state (to play by default; any = every game). Text over title, developer, publisher and genres, ignoring
    /// case and accents, every word found; on a platform code; with a genre; with a mode (<c>coop</c> = local or online coop);
    /// for players up to a PEGI age; loved by every profile. Very wanted first, then by title.
    /// </summary>
    public async Task<List<VideoGameDto>> SearchAsync(Guid householdId, string? state, string? query, string? platform, string? genre,
        string? mode, int? pegi, bool loved, CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(state) ? "toplay" : state.Trim();
        if (!SearchStates.Contains(code))
            throw new ArgumentException("État : toplay, playing, wanted, suggested, done, dropped, notwanted ou any.");
        if (!string.IsNullOrWhiteSpace(platform) && !VideoGame.Platforms.ContainsKey(platform.Trim()))
            throw new ArgumentException($"Plateforme : {string.Join(", ", VideoGame.Platforms.Keys)}.");
        var wantedMode = string.IsNullOrWhiteSpace(mode) ? null : mode.Trim();
        if (wantedMode is not null && wantedMode != "coop" && !VideoGame.Modes.ContainsKey(wantedMode))
            throw new ArgumentException($"Mode : coop, {string.Join(", ", VideoGame.Modes.Keys)}.");
        var games = await db.VideoGames.Where(g => g.HouseholdId == householdId).ToListAsync(ct);
        var profiles = await ProfilesAsync(householdId, ct);
        var words = Normalize(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var ids = profiles.Select(p => p.Id).ToList();
        return games
            .Where(g => code == "any" || g.State == code)
            .Where(g => words.Length == 0 || words.All(Normalize(string.Join(' ', [g.Title, g.Developer ?? "", g.Publisher ?? "", .. g.Genres])).Contains))
            .Where(g => string.IsNullOrWhiteSpace(platform) || g.PlatformCodes.Contains(platform.Trim()))
            .Where(g => string.IsNullOrWhiteSpace(genre) || g.Genres.Contains(genre.Trim(), StringComparer.OrdinalIgnoreCase))
            .Where(g => wantedMode is null || (wantedMode == "coop" ? g.ModeCodes.Any(m => m.StartsWith("coop", StringComparison.Ordinal)) : g.ModeCodes.Contains(wantedMode)))
            .Where(g => pegi is not { } age || g.Pegi is { } p && p <= age)
            .Where(g => !loved || g.LovedBy(ids))
            .OrderByDescending(g => g.VeryWanted).ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => Dto(g, profiles)).ToList();
    }

    public async Task<VideoGameDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct) =>
        await FindAsync(householdId, id, ct) is { } game ? await DtoAsync(game, ct) : null;

    /// <summary>The genres already used by the household's games, in alphabetical order.</summary>
    public async Task<List<string>> GenresAsync(Guid householdId, CancellationToken ct) =>
        (await db.VideoGames.Where(g => g.HouseholdId == householdId).Select(g => g.Genres).ToListAsync(ct))
            .SelectMany(c => c).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<VideoGameDto> CreateAsync(Guid householdId, VideoGameCreateRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var code = string.IsNullOrWhiteSpace(r.State) ? "toplay" : r.State.Trim();
        var game = code == "suggested"
            ? VideoGame.CreateSuggested(householdId, r.Title, r.SuggestionReason ?? "", VideoGamesClock.Today(clock), now)
            : VideoGame.Create(householdId, r.Title, code, now);
        game.Update(r.Title, r.Year, r.Developer, r.Publisher, r.Platforms, r.Genres, r.MinPlayers, r.MaxPlayers, r.Modes, r.Pegi,
            r.Description, r.Notes, now);
        if (r.VeryWanted) game.SetVeryWanted(true, now);
        db.VideoGames.Add(game);
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Replaces the card (not the state, nor the play time).</summary>
    public async Task<VideoGameDto?> UpdateAsync(Guid householdId, Guid id, VideoGameRequest r, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        game.Update(r.Title, r.Year, r.Developer, r.Publisher, r.Platforms, r.Genres, r.MinPlayers, r.MaxPlayers, r.Modes, r.Pegi,
            r.Description, r.Notes, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Deletes the game, its ratings and its cover.</summary>
    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return false;
        var path = game.ImagePath;
        db.VideoGames.Remove(game);
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(path, e => logger.LogError(e, "Unable to remove deleted video game cover"));
        return true;
    }

    // States

    public Task<VideoGameDto?> MarkWantedAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkWanted(clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> MarkToPlayAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkToPlay(clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> StartAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.Start(clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> FinishAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.Finish(VideoGamesClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> DropAsync(Guid householdId, Guid id, string? reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.Drop(reason, clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> MarkNotWantedAsync(Guid householdId, Guid id, string? reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.MarkNotWanted(reason, clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> SetVeryWantedAsync(Guid householdId, Guid id, bool veryWanted, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.SetVeryWanted(veryWanted, clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> SuggestAsync(Guid householdId, Guid id, string reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.Suggest(reason, VideoGamesClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> AcceptSuggestionAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.AcceptSuggestion(clock.GetUtcNow()), ct);

    public Task<VideoGameDto?> UpdateProgressAsync(Guid householdId, Guid id, VideoGameProgressRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, g => g.UpdateProgress(r.Hours, r.Progress, r.LastPlayedOn, r.FinishedOn,
            VideoGamesClock.Today(clock), clock.GetUtcNow()), ct);

    // Household ratings

    /// <summary>The current rating and comment of a profile of the household; both empty remove it.</summary>
    public async Task<VideoGameDto?> RateAsync(Guid householdId, Guid id, Guid profileId, int? rating, string? comment, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        if (!await db.MemberProfiles.AnyAsync(p => p.Id == profileId && p.HouseholdId == householdId, ct))
            throw new ArgumentException("Profil introuvable dans ton foyer.");
        game.Rate(profileId, rating, comment, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    // Cover

    public async Task<(string? Path, string? ContentType)> ImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var image = await db.VideoGames.Where(g => g.Id == id && g.HouseholdId == householdId)
            .Select(g => new { g.ImagePath, g.ImageContentType }).SingleOrDefaultAsync(ct);
        return (image?.ImagePath, image?.ImageContentType);
    }

    public async Task<VideoGameDto?> ReplaceImageAsync(Guid householdId, Guid id, Stream content, long length, string? contentType, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        await images.ReplaceImageAsync(content, length, contentType, game.ImagePath,
            stored => game.SetImage(stored.FileName, stored.ContentType), () => db.SaveChangesAsync(ct), logger, ct);
        return await DtoAsync(game, ct);
    }

    /// <summary>Downloads a cover found by the assistant, then stores it like an upload.</summary>
    public async Task<VideoGameDto?> ReplaceImageFromUrlAsync(Guid householdId, Guid id, string url, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is null) return null;
        var image = await remoteImages.DownloadAsync(url, ct);
        using var content = new MemoryStream(image.Bytes);
        return await ReplaceImageAsync(householdId, id, content, image.Bytes.Length, image.ContentType, ct);
    }

    public async Task<VideoGameDto?> RemoveImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        var oldPath = game.ImagePath;
        game.RemoveImage();
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(oldPath, e => logger.LogError(e, "Unable to remove video game cover"));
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

    private async Task<VideoGameDto> DtoAsync(VideoGame game, CancellationToken ct) => Dto(game, await ProfilesAsync(game.HouseholdId, ct));

    private static VideoGameDto Dto(VideoGame g, List<Profile> profiles)
    {
        var ratings = profiles.Select(p => g.Ratings.SingleOrDefault(r => r.MemberProfileId == p.Id) is { } r
            ? new VideoGameRatingDto(p.Id, p.Name, r.Rating, r.Comment)
            : new VideoGameRatingDto(p.Id, p.Name, null, null)).ToList();
        return new VideoGameDto(g.Id, g.Title, g.Year, g.Developer, g.Publisher, g.PlatformCodes.ToList(), g.Genres.ToList(), g.MinPlayers,
            g.MaxPlayers, g.ModeCodes.ToList(), g.Pegi, g.Description, g.Notes, g.State, g.VeryWanted, g.DroppedReason, g.NotWantedReason,
            g.SuggestedOn, g.SuggestionReason, g.HoursPlayed, g.Progress, g.LastPlayedOn, g.FinishedOn.ToList(), g.HasImage, g.Mean,
            g.LovedBy(profiles.Select(p => p.Id).ToList()), ratings, g.UpdatedAt);
    }

    private async Task<VideoGameDto?> ChangeAsync(Guid householdId, Guid id, Action<VideoGame> change, CancellationToken ct)
    {
        var game = await FindAsync(householdId, id, ct);
        if (game is null) return null;
        change(game);
        await db.SaveChangesAsync(ct);
        return await DtoAsync(game, ct);
    }

    private Task<VideoGame?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        db.VideoGames.SingleOrDefaultAsync(g => g.Id == id && g.HouseholdId == householdId, ct);
}
