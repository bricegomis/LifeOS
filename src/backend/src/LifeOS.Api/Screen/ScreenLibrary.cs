using System.ComponentModel.DataAnnotations;
using LifeOS.Api.Files;
using LifeOS.Api.Households;
using LifeOS.Application.Screen;
using LifeOS.Domain.Common;
using LifeOS.Domain.Screen;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Screen;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Screen;

/// <summary>
/// The household's films and series (ADR 0025), shared by the endpoints and the assistant tools; rules in
/// <see cref="ScreenTitle"/>. A null result means "not in this household". A title belongs to the household; its viewings name
/// the profiles who saw them. The main profile is the user's: the library's states are theirs, and a series is followed by them.
/// </summary>
public sealed class ScreenLibrary(LifeOSDbContext db, ScreenImageStorage images, IRemoteImageSource remoteImages, HouseholdProfilesReader profiles,
    IPublicRatingsSource publicRatings, TimeProvider clock, ILogger<ScreenLibrary> logger)
{
    /// <summary>
    /// Whole titles, with one query per table: joined in a single one, each episode of a series comes back once per tick, season
    /// rating and viewer (519 episodes and 39 ticks make 20,000 rows), and the library took seconds to answer.
    /// </summary>
    private IQueryable<ScreenTitle> Titles => db.ScreenTitles.AsSplitQuery();

    /// <summary>
    /// Titles filtered by the main profile's state (all = every state but suggested and notwanted; inprogress = watching and
    /// uptodate; any = every title; kids = films « à voir » for at least one other profile, whatever the main one did, by title), text (title and genres, ignoring case and accents, every word found), kind, genre and production;
    /// suggested first, then in progress, to watch, watched, abandoned and not for me, by title.
    /// </summary>
    public async Task<List<ScreenTitleDto>> SearchAsync(Guid householdId, string? state, string? query, string? kind, string? genre,
        string? production, CancellationToken ct)
    {
        var code = string.IsNullOrWhiteSpace(state) ? "all" : state.Trim();
        if (code is not ("all" or "any" or "inprogress" or "kids") && !ScreenTitle.States.ContainsKey(code))
            throw new ArgumentException("État : all, any, inprogress, kids, suggested, towatch, watching, uptodate, watched, abandoned ou notwanted.");
        var household = await profiles.AllAsync(householdId, ct);
        var main = household.Main;
        var titles = await Titles.AsNoTracking().Where(t => t.HouseholdId == householdId
            && (kind == null || t.Kind == kind) && (production == null || t.Production == production)).ToListAsync(ct);
        var found = titles
                .Where(t => code switch
                {
                    "any" => true,
                    "all" => t.StateFor(main) is not ("notwanted" or "suggested"),
                    "inprogress" => t.StateFor(main) is "watching" or "uptodate",
                    "kids" => !t.IsSeries && household.Others.Any(p => t.StateFor(p) == "towatch"),
                    _ => t.StateFor(main) == code,
                })
                .Where(t => string.IsNullOrWhiteSpace(genre) || t.Genres.Contains(genre.Trim(), StringComparer.OrdinalIgnoreCase))
                .Where(t => SearchText.Matches(query, [t.Title, .. t.Genres]));
        // « À voir enfants » is a plain list by title; the other tabs follow the main profile's state.
        return (code == "kids" ? found.OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase) : Ordered(found, main))
            .Select(t => ScreenTitleDto.From(t, false, household)).ToList();
    }

    public async Task<ScreenTitleDto?> GetAsync(Guid householdId, Guid id, CancellationToken ct) =>
        await FindAsync(householdId, id, ct) is { } title ? ScreenTitleDto.From(title, true, await profiles.AllAsync(householdId, ct)) : null;

    /// <summary>The genres already used by the household's titles, in alphabetical order.</summary>
    public async Task<List<string>> GenresAsync(Guid householdId, CancellationToken ct) =>
        (await db.ScreenTitles.Where(t => t.HouseholdId == householdId).Select(t => t.Genres).ToListAsync(ct))
            .SelectMany(g => g).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<ScreenTitleDto> CreateAsync(Guid householdId, ScreenTitleCreateRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var household = await profiles.AllAsync(householdId, ct);
        var title = ScreenTitle.Create(householdId, r.Kind, r.Title, r.Year, r.DurationMinutes, r.Production, r.Genres, r.Notes, now);
        if (!string.IsNullOrWhiteSpace(r.Summary)) title.SetSummary(r.Summary, now);
        var today = ScreenClock.Today(clock);
        switch (string.IsNullOrWhiteSpace(r.State) ? "towatch" : r.State.Trim())
        {
            case "towatch": break;
            case "watched":
                title.AddPastViewing("watched", null, null, household.Pick(r.ProfileIds).Select(p => new ViewerInput(p, null, null)).ToList(),
                    null, false, today, now);
                break;
            case "notwanted": title.MarkNotWanted(null, now); break;
            case "suggested": title.Suggest(r.SuggestionReason ?? "", household.Pick(r.ProfileIds), today, now); break;
            default: throw new ArgumentException("État de départ : towatch, watched, notwanted ou suggested.");
        }
        db.ScreenTitles.Add(title);
        await db.SaveChangesAsync(ct);
        await TryLookUpRatingsAsync(title, ct);
        return ScreenTitleDto.From(title, true, household);
    }

    /// <summary>A new title or year is matched again on the rating sites.</summary>
    public async Task<ScreenTitleDto?> UpdateAsync(Guid householdId, Guid id, ScreenTitleRequest r, CancellationToken ct)
    {
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return null;
        title.Update(r.Title, r.Year, r.DurationMinutes, r.Production, r.Genres, r.Notes, clock.GetUtcNow());
        if (r.Summary is not null) title.SetSummary(r.Summary, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        // A summary removed goes back to TMDB's at once.
        if (title.RatingsCheckedAt is null || (r.Summary is not null && title.Summary is null)) await TryLookUpRatingsAsync(title, ct);
        return ScreenTitleDto.From(title, true, await profiles.AllAsync(householdId, ct));
    }

    // Public ratings (ADR 0027)

    /// <summary>Asks the rating sites again now, optionally with the right TMDB id when the title was matched with another one.</summary>
    public async Task<ScreenTitleDto?> RefreshRatingsAsync(Guid householdId, Guid id, int? tmdbId, CancellationToken ct)
    {
        if (!publicRatings.Enabled)
            throw new ArgumentException("Les notes du public ne sont pas configurées : ajoute une clé TMDB ou OMDb sur le serveur.");
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return null;
        if (tmdbId is { } tmdb) title.MatchTmdb(tmdb);
        var result = await LookUpRatingsAsync(title, ct);
        if (result.Tmdb is null && result.Omdb is null)
            throw new ArgumentException("Les sites de notes n'ont pas répondu ; réessaie plus tard.");
        return ScreenTitleDto.From(title, true, await profiles.AllAsync(householdId, ct));
    }

    public const int MaxBatchRefresh = 50;
    public static readonly TimeSpan RecentlyChecked = TimeSpan.FromHours(24);

    /// <summary>
    /// Asks the rating sites again for several titles of the household, one result line each; a title that fails never stops the
    /// others. Without <paramref name="force"/>, a title checked in the last 24 hours is skipped; with
    /// <paramref name="onlyMissingSummary"/>, a title that has a summary is skipped. Without ids, picks up to
    /// <see cref="MaxBatchRefresh"/> titles of the household that would not be skipped, the least recently checked first.
    /// </summary>
    public async Task<List<ScreenRefreshResultDto>> RefreshRatingsBatchAsync(Guid householdId, IReadOnlyList<Guid>? ids, bool force,
        bool onlyMissingSummary, CancellationToken ct)
    {
        if (!publicRatings.Enabled)
            throw new ArgumentException("Les notes du public ne sont pas configurées : ajoute une clé TMDB ou OMDb sur le serveur.");
        if (ids is { Count: > MaxBatchRefresh }) throw new ArgumentException($"Au plus {MaxBatchRefresh} titres par appel.");
        var recent = clock.GetUtcNow() - RecentlyChecked;
        if (ids is { Count: > 0 })
        {
            var wanted = ids.Distinct().ToList();
            var found = await Titles.Where(t => t.HouseholdId == householdId && wanted.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
            var results = new List<ScreenRefreshResultDto>();
            foreach (var id in wanted)
                results.Add(found.TryGetValue(id, out var title)
                    ? await RefreshOneAsync(title, force, onlyMissingSummary, recent, ct)
                    : new ScreenRefreshResultDto(id, null, "notfound", "Titre introuvable dans ton foyer.", false, null));
            return results;
        }
        var titles = await Titles.Where(t => t.HouseholdId == householdId
                && (!onlyMissingSummary || t.Summary == null)
                && (force || t.RatingsCheckedAt == null || t.RatingsCheckedAt < recent))
            .OrderBy(t => t.RatingsCheckedAt != null).ThenBy(t => t.RatingsCheckedAt).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id).Take(MaxBatchRefresh).ToListAsync(ct);
        var lines = new List<ScreenRefreshResultDto>();
        foreach (var title in titles) lines.Add(await RefreshOneAsync(title, force, onlyMissingSummary, recent, ct));
        return lines;
    }

    private async Task<ScreenRefreshResultDto> RefreshOneAsync(ScreenTitle title, bool force, bool onlyMissingSummary, DateTimeOffset recent,
        CancellationToken ct)
    {
        ScreenRefreshResultDto Line(string status, string? message, bool summaryUpdated = false) =>
            new(title.Id, title.Title, status, message, summaryUpdated, title.TmdbId);
        if (onlyMissingSummary && !string.IsNullOrWhiteSpace(title.Summary)) return Line("skipped", "A déjà un résumé.");
        if (!force && title.RatingsCheckedAt >= recent) return Line("skipped", "Vérifié il y a moins de 24 h (force = true pour redemander).");
        var summary = title.Summary;
        try
        {
            var result = await LookUpRatingsAsync(title, ct);
            return result.Tmdb is null && result.Omdb is null
                ? Line("error", "Les sites de notes n'ont pas répondu ; réessaie plus tard.")
                : Line("ok", result.Tmdb is null ? "TMDB n'a rien trouvé : donnez le bon tmdbId avec refresh_screen_title_ratings." : null,
                    title.Summary != summary);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Notes du public non récupérées pour le titre {TitleId}.", title.Id);
            return Line("error", e is ArgumentException ? e.Message : "Les sites de notes n'ont pas répondu ; réessaie plus tard.",
                title.Summary != summary);
        }
    }

    /// <summary>
    /// For the background refresh: titles of every household never looked up (or whose last lookup was incomplete) first,
    /// then those checked more than <paramref name="staleAfter"/> ago, <paramref name="max"/> at most.
    /// </summary>
    public async Task<int> RefreshDueRatingsAsync(int max, TimeSpan staleAfter, CancellationToken ct)
    {
        if (!publicRatings.Enabled) return 0;
        var stale = clock.GetUtcNow() - staleAfter;
        var titles = await Titles.Where(t => t.RatingsCheckedAt == null || t.RatingsCheckedAt < stale)
            .OrderBy(t => t.RatingsCheckedAt != null).ThenBy(t => t.RatingsCheckedAt).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id).Take(max).ToListAsync(ct);
        foreach (var title in titles) await TryLookUpRatingsAsync(title, ct);
        return titles.Count;
    }

    /// <summary>Never fails the action that triggered it: a lookup that goes wrong is logged and retried by the background refresh.</summary>
    private async Task TryLookUpRatingsAsync(ScreenTitle title, CancellationToken ct)
    {
        if (!publicRatings.Enabled) return;
        try { await LookUpRatingsAsync(title, ct); }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Notes du public non récupérées pour le titre {TitleId}.", title.Id);
        }
    }

    /// <summary>
    /// Keeps what each site answered (a site that failed keeps its previous ratings), marks the title checked when every
    /// configured site answered, keeps TMDB's French synopsis unless a summary was written, and stores TMDB's poster when
    /// the title has none.
    /// </summary>
    private async Task<PublicRatingsResult> LookUpRatingsAsync(ScreenTitle title, CancellationToken ct)
    {
        var result = await publicRatings.LookupAsync(new PublicRatingsQuery(title.Kind, title.Title, title.Year, title.TmdbId, title.ImdbId), ct);
        if (result.Tmdb is { } tmdb)
        {
            title.ApplyTmdb(tmdb.TmdbId, tmdb.ImdbId, tmdb.Rating, tmdb.Votes);
            title.ApplyTmdbSummary(tmdb.Overview);
        }
        if (result.Omdb is { } omdb) title.ApplyOmdb(omdb.ImdbId, omdb.Imdb, omdb.ImdbVotes, omdb.RottenTomatoes, omdb.Metacritic);
        if (result.Complete) title.MarkRatingsChecked(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        if (!title.HasImage)
            await images.TryStoreFromSourceAsync(remoteImages, result.Tmdb?.PosterUrl, stored => title.SetImage(stored.FileName, stored.ContentType),
                () => db.SaveChangesAsync(ct), logger, ct);
        return result;
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return false;
        var image = title.ImagePath;
        db.ScreenTitles.Remove(title);
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(image, e => logger.LogError(e, "Unable to remove deleted title poster"));
        return true;
    }

    public Task<ScreenTitleDto?> AddSeasonAsync(Guid householdId, Guid id, int episodeCount, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.AddSeason(episodeCount, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> UpsertEpisodesAsync(Guid householdId, Guid id, int season, ScreenEpisodesRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.UpsertEpisodes(season,
            r.Episodes.Select(e => new EpisodeInfo(e.Number, e.Title, e.AiredOn)), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> RemoveSeasonAsync(Guid householdId, Guid id, int season, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.RemoveSeason(season, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> RateSeasonAsync(Guid householdId, Guid id, int season, int? rating, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.RateSeason(season, rating, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> UpdateEpisodeAsync(Guid householdId, Guid id, Guid episodeId, ScreenEpisodeRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.UpdateEpisode(episodeId, r.Title, r.AiredOn, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> RemoveEpisodeAsync(Guid householdId, Guid id, Guid episodeId, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.RemoveEpisode(episodeId, clock.GetUtcNow()), ct);

    /// <summary>A series is followed by the main profile: a tick that starts a viewing starts it for them.</summary>
    public Task<ScreenTitleDto?> TickAsync(Guid householdId, Guid id, Guid episodeId, ScreenTickRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) =>
        {
            if (r.UpTo) t.TickUpTo(episodeId, r.Day, p.Main, ScreenClock.Today(clock), clock.GetUtcNow());
            else t.Tick([episodeId], r.Day, p.Main, ScreenClock.Today(clock), clock.GetUtcNow());
        }, ct);

    public Task<ScreenTitleDto?> UntickAsync(Guid householdId, Guid id, Guid episodeId, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.Untick(episodeId, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> FinishAsync(Guid householdId, Guid id, ScreenFinishRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) =>
            t.Finish(r.Day, Viewers(p, r.Viewers, r.Rating, r.Review), ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> AbandonAsync(Guid householdId, Guid id, ScreenAbandonRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.Abandon(r.Day, p.Pick(r.ProfileIds), r.Reason, ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    /// <summary>The library's quick « Vu » of a film, for the profiles given who have not seen it yet.</summary>
    public Task<ScreenTitleDto?> MarkSeenAsync(Guid householdId, Guid id, List<Guid>? profileIds, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.MarkSeen(p.Pick(profileIds), ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> UnmarkSeenAsync(Guid householdId, Guid id, List<Guid>? profileIds, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.UnmarkSeen(p.Pick(profileIds), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> ResumeAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.Resume(clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> RewatchAsync(Guid householdId, Guid id, DateOnly? day, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.StartViewing(day, p.Main, ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> AddPastViewingAsync(Guid householdId, Guid id, ScreenPastViewingRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.AddPastViewing(r.Outcome.Trim(), r.StartedOn, r.FinishedOn,
            Viewers(p, r.Viewers, r.Rating, r.Review), r.Reason, r.AllEpisodes, ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> UpdateViewingAsync(Guid householdId, Guid id, Guid viewingId, ScreenViewingUpdateRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.UpdateViewing(viewingId, r.StartedOn, r.FinishedOn, r.Reason,
            r.Viewers is null ? null : Viewers(p, r.Viewers, null, null), ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> RemoveViewingAsync(Guid householdId, Guid id, Guid viewingId, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.RemoveViewing(viewingId, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> MarkNotWantedAsync(Guid householdId, Guid id, string? reason, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.MarkNotWanted(reason, clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> ClearNotWantedAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.ClearNotWanted(clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> SuggestAsync(Guid householdId, Guid id, ScreenSuggestionRequest r, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, p) => t.Suggest(r.Reason, p.Pick(r.ForProfiles), ScreenClock.Today(clock), clock.GetUtcNow()), ct);

    public Task<ScreenTitleDto?> AcceptSuggestionAsync(Guid householdId, Guid id, CancellationToken ct) =>
        ChangeAsync(householdId, id, t => t.AcceptSuggestion(clock.GetUtcNow()), ct);

    /// <summary>The viewers given, each a profile of the household; none = the main profile with the rating and review given.</summary>
    private static List<ViewerInput> Viewers(HouseholdProfiles profiles, List<ScreenViewerRequest>? viewers, int? rating, string? review)
    {
        if (viewers is not { Count: > 0 }) return [new ViewerInput(profiles.Main, rating, review)];
        profiles.Pick(viewers.Select(v => v.MemberProfileId));
        return viewers.Select(v => new ViewerInput(v.MemberProfileId, v.Rating, v.Review)).ToList();
    }

    public async Task<(string? Path, string? ContentType)> ImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var image = await db.ScreenTitles.Where(t => t.Id == id && t.HouseholdId == householdId)
            .Select(t => new { t.ImagePath, t.ImageContentType }).SingleOrDefaultAsync(ct);
        return (image?.ImagePath, image?.ImageContentType);
    }

    public async Task<ScreenTitleDto?> ReplaceImageAsync(Guid householdId, Guid id, Stream content, long length, string? contentType, CancellationToken ct)
    {
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return null;
        await images.ReplaceImageAsync(content, length, contentType, title.ImagePath,
            stored => title.SetImage(stored.FileName, stored.ContentType), () => db.SaveChangesAsync(ct), logger, ct);
        return ScreenTitleDto.From(title, true, await profiles.AllAsync(householdId, ct));
    }

    /// <summary>Downloads a poster found by the assistant, then stores it like an upload.</summary>
    public async Task<ScreenTitleDto?> ReplaceImageFromUrlAsync(Guid householdId, Guid id, string url, CancellationToken ct)
    {
        if (await FindAsync(householdId, id, ct) is null) return null;
        var image = await remoteImages.DownloadAsync(url, ct);
        using var content = new MemoryStream(image.Bytes);
        return await ReplaceImageAsync(householdId, id, content, image.Bytes.Length, image.ContentType, ct);
    }

    public async Task<ScreenTitleDto?> RemoveImageAsync(Guid householdId, Guid id, CancellationToken ct)
    {
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return null;
        var oldPath = title.ImagePath;
        title.RemoveImage();
        await db.SaveChangesAsync(ct);
        images.DeleteQuietly(oldPath, e => logger.LogError(e, "Unable to remove title poster"));
        return ScreenTitleDto.From(title, true, await profiles.AllAsync(householdId, ct));
    }

    /// <summary>
    /// By the main profile's state: suggested first, then in progress, up to date, to watch, watched, abandoned and not for me;
    /// by title.
    /// </summary>
    public static IEnumerable<ScreenTitle> Ordered(IEnumerable<ScreenTitle> titles, Guid main) => titles
        .OrderBy(t => t.StateFor(main) switch
        {
            "suggested" => 0, "watching" => 1, "uptodate" => 2, "towatch" => 3, "watched" => 4, "abandoned" => 5, _ => 6,
        })
        .ThenBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase);

    private Task<ScreenTitleDto?> ChangeAsync(Guid householdId, Guid id, Action<ScreenTitle> change, CancellationToken ct) =>
        ChangeAsync(householdId, id, (t, _) => change(t), ct);

    private async Task<ScreenTitleDto?> ChangeAsync(Guid householdId, Guid id, Action<ScreenTitle, HouseholdProfiles> change, CancellationToken ct)
    {
        var title = await FindAsync(householdId, id, ct);
        if (title is null) return null;
        var household = await profiles.AllAsync(householdId, ct);
        change(title, household);
        await db.SaveChangesAsync(ct);
        return ScreenTitleDto.From(title, true, household);
    }

    private Task<ScreenTitle?> FindAsync(Guid householdId, Guid id, CancellationToken ct) =>
        Titles.SingleOrDefaultAsync(t => t.Id == id && t.HouseholdId == householdId, ct);
}
