using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using LifeOS.Api.Files;
using LifeOS.Application.Screen;
using LifeOS.Domain.Screen;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Screen;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.Api.Screen;

/// <param name="Production">For a series: running (default), ended or cancelled (stopped by its makers without a real ending).</param>
/// <param name="DurationMinutes">For a film.</param>
/// <param name="Summary">The French plot summary: null keeps it as it is (TMDB's or written), blank removes it, a text replaces it.</param>
public sealed record ScreenTitleRequest(
    [property: Required, StringLength(ScreenTitle.MaxTitleLength)] string Title,
    [property: Range(ScreenTitle.MinYear, ScreenTitle.MaxYear)] int? Year,
    [property: Range(1, ScreenTitle.MaxDurationMinutes)] int? DurationMinutes,
    string? Production,
    List<string>? Genres,
    [property: StringLength(ScreenTitle.MaxNotesLength)] string? Notes,
    [property: StringLength(ScreenTitle.MaxSummaryLength)] string? Summary = null);

/// <param name="Kind">film or series, fixed at creation.</param>
/// <param name="State">How the title enters the library: towatch (default), watched (already seen, without dates), notwanted,
/// or suggested (by the assistant, with <paramref name="SuggestionReason"/>).</param>
/// <param name="ProfileIds">For watched: who saw it; for suggested: for whom. Empty = the main profile.</param>
/// <param name="Summary">The French plot summary; empty = TMDB's synopsis when it has one.</param>
public sealed record ScreenTitleCreateRequest(
    [property: Required] string Kind,
    [property: Required, StringLength(ScreenTitle.MaxTitleLength)] string Title,
    [property: Range(ScreenTitle.MinYear, ScreenTitle.MaxYear)] int? Year = null,
    [property: Range(1, ScreenTitle.MaxDurationMinutes)] int? DurationMinutes = null,
    string? Production = null,
    List<string>? Genres = null,
    [property: StringLength(ScreenTitle.MaxNotesLength)] string? Notes = null,
    string? State = null,
    [property: StringLength(ScreenTitle.MaxSuggestionLength)] string? SuggestionReason = null,
    List<Guid>? ProfileIds = null,
    [property: StringLength(ScreenTitle.MaxSummaryLength)] string? Summary = null);

public sealed record ScreenSeasonCreateRequest([property: Range(1, ScreenTitle.MaxEpisodesPerSeason)] int EpisodeCount);

public sealed record ScreenEpisodeInfoRequest(
    [property: Range(1, ScreenTitle.MaxEpisodesPerSeason)] int Number,
    [property: StringLength(ScreenEpisode.MaxTitleLength)] string? Title,
    DateOnly? AiredOn);

public sealed record ScreenEpisodesRequest([property: Required] List<ScreenEpisodeInfoRequest> Episodes);

public sealed record ScreenEpisodeRequest([property: StringLength(ScreenEpisode.MaxTitleLength)] string? Title, DateOnly? AiredOn);

/// <param name="UpTo">« Vu jusqu'ici » : also ticks every episode before this one.</param>
public sealed record ScreenTickRequest(DateOnly? Day, bool UpTo = false);

public sealed record ScreenSeasonRatingRequest([property: Range(0, 10)] int? Rating);

public sealed record ScreenDayRequest(DateOnly? Day);

/// <summary>A profile who saw a viewing, with their own rating 0..10 and review (only for a viewing watched to the end).</summary>
public sealed record ScreenViewerRequest(Guid MemberProfileId, [property: Range(0, 10)] int? Rating = null,
    [property: StringLength(ScreenViewing.MaxReviewLength)] string? Review = null);

/// <param name="Viewers">Who saw it, each with a rating and a review; empty = the main profile with
/// <paramref name="Rating"/> and <paramref name="Review"/>. A series is followed by one profile.</param>
public sealed record ScreenFinishRequest(DateOnly? Day, [property: Range(0, 10)] int? Rating = null,
    [property: StringLength(ScreenViewing.MaxReviewLength)] string? Review = null, List<ScreenViewerRequest>? Viewers = null);

/// <param name="ProfileIds">For a film: who stopped watching; empty = the main profile.</param>
public sealed record ScreenAbandonRequest(DateOnly? Day, [property: StringLength(ScreenTitle.MaxReasonLength)] string? Reason,
    List<Guid>? ProfileIds = null);

/// <param name="ProfileIds">Empty = the main profile.</param>
public sealed record ScreenProfilesRequest(List<Guid>? ProfileIds = null);

/// <param name="Outcome">watched or abandoned (a viewing already over).</param>
/// <param name="AllEpisodes">For a series: tick every known episode in this viewing.</param>
/// <param name="Viewers">Who saw it, each with a rating and a review; empty = the main profile with
/// <paramref name="Rating"/> and <paramref name="Review"/>.</param>
public sealed record ScreenPastViewingRequest(
    [property: Required] string Outcome,
    DateOnly? StartedOn,
    DateOnly? FinishedOn,
    [property: Range(0, 10)] int? Rating,
    [property: StringLength(ScreenViewing.MaxReviewLength)] string? Review,
    [property: StringLength(ScreenTitle.MaxReasonLength)] string? Reason,
    bool AllEpisodes = false,
    List<ScreenViewerRequest>? Viewers = null);

/// <param name="Viewers">Who saw it, with their ratings and reviews, replacing the previous list; null = unchanged.</param>
public sealed record ScreenViewingUpdateRequest(
    DateOnly? StartedOn,
    DateOnly? FinishedOn,
    [property: StringLength(ScreenTitle.MaxReasonLength)] string? Reason,
    List<ScreenViewerRequest>? Viewers = null);

public sealed record ScreenReasonRequest([property: StringLength(ScreenTitle.MaxReasonLength)] string? Reason);

/// <param name="TmdbId">The right TMDB id when the title was matched with another film or series; empty = look up again.</param>
public sealed record ScreenRatingsRefreshRequest([property: Range(1, int.MaxValue)] int? TmdbId = null);

/// <summary>What the public thinks (ADR 0027): TMDB and IMDb on 10, Rotten Tomatoes and Metacritic on 100; null = unknown.</summary>
/// <param name="CheckedAt">When the rating sites last answered; null = not looked up yet.</param>
public sealed record ScreenPublicRatingsDto(int? TmdbId, string? ImdbId, decimal? Tmdb, int? TmdbVotes, decimal? Imdb, int? ImdbVotes,
    int? RottenTomatoes, int? Metacritic, DateTimeOffset? CheckedAt);

/// <param name="ForProfiles">The profiles the suggestion is for; empty = the main profile.</param>
public sealed record ScreenSuggestionRequest([property: Required, StringLength(ScreenTitle.MaxSuggestionLength)] string Reason,
    List<Guid>? ForProfiles = null);

/// <param name="Seen">Ticked in the viewing shown (in progress, else the last one).</param>
public sealed record ScreenEpisodeDto(Guid Id, int Season, int Number, string? Title, DateOnly? AiredOn, bool Seen, DateOnly? WatchedOn);

/// <param name="Rating">The season's rating in the viewing shown.</param>
/// <param name="Episodes">Only on a single title (null in a search).</param>
public sealed record ScreenSeasonDto(int Number, int EpisodeCount, int Seen, int? Rating, List<ScreenEpisodeDto>? Episodes);

public sealed record ScreenSeasonRatingDto(int Season, int Rating);

public sealed record ScreenViewerDto(Guid MemberProfileId, int? Rating, string? Review);

/// <param name="Viewers">Who saw it, the main profile first, each with their rating and review.</param>
public sealed record ScreenViewingDto(Guid Id, string Outcome, DateOnly? StartedOn, DateOnly? FinishedOn, List<ScreenViewerDto> Viewers,
    string? AbandonReason, int EpisodesSeen, List<ScreenSeasonRatingDto> SeasonRatings);

/// <summary>Where a profile of the household stands with the title.</summary>
/// <param name="State">The profile's state: their last viewing decides, else the household's marks.</param>
/// <param name="Seen">Seen to the end at least once.</param>
public sealed record ScreenProfileStateDto(Guid MemberProfileId, string Name, string State, bool Seen, int WatchCount, int? LastRating,
    DateOnly? LastFinishedOn);

/// <param name="State">The main profile's state (the user's): suggested, towatch, watching, uptodate, watched, abandoned or
/// notwanted, computed from their viewings; suggested and notwanted apply to the whole household. Each profile's own state is
/// in <paramref name="Profiles"/>.</param>
/// <param name="SuggestionReason">Why the assistant suggested it (kept once accepted).</param>
/// <param name="SuggestedFor">The profiles the suggestion was made for.</param>
/// <param name="LastRating">The main profile's latest rating.</param>
/// <param name="WatchCount">Viewings the main profile saw to the end.</param>
/// <param name="Profiles">Every profile of the household, the main one first.</param>
/// <param name="EpisodesSeen">Episodes ticked in the viewing shown (in progress, else the last one).</param>
/// <param name="NextEpisode">The next episode to watch in the viewing in progress, or the first one of a series never started.</param>
/// <param name="Seasons">Each season with its counts and rating (episodes only on a single title); null when the assistant
/// asked for the summary only.</param>
/// <param name="Viewings">Oldest first.</param>
public sealed record ScreenTitleDto(
    Guid Id,
    string Kind,
    string Title,
    int? Year,
    int? DurationMinutes,
    string? Production,
    List<string> Genres,
    string? Notes,
    string? Summary,
    bool SummaryFromTmdb,
    string State,
    string? NotWantedReason,
    DateOnly? SuggestedOn,
    string? SuggestionReason,
    List<Guid> SuggestedFor,
    int? LastRating,
    int WatchCount,
    int EpisodesTotal,
    int EpisodesSeen,
    ScreenEpisodeDto? NextEpisode,
    DateOnly? StartedOn,
    DateOnly? LastFinishedOn,
    bool HasImage,
    ScreenPublicRatingsDto PublicRatings,
    List<ScreenSeasonDto>? Seasons,
    List<ScreenViewingDto> Viewings,
    List<ScreenProfileStateDto> Profiles,
    DateTimeOffset UpdatedAt)
{
    public static ScreenTitleDto From(ScreenTitle t, bool withEpisodes, HouseholdProfiles profiles)
    {
        var shown = t.ShownViewing;
        ScreenEpisodeDto Episode(ScreenEpisode e)
        {
            var tick = shown?.Ticks.SingleOrDefault(k => k.EpisodeId == e.Id);
            return new ScreenEpisodeDto(e.Id, e.Season, e.Number, e.Title, e.AiredOn, tick is not null, tick?.WatchedOn);
        }
        var seasons = t.OrderedEpisodes.GroupBy(e => e.Season).Select(g =>
        {
            var episodes = g.ToList();
            return new ScreenSeasonDto(g.Key, episodes.Count, episodes.Count(e => shown?.HasTick(e.Id) == true),
                shown?.SeasonRatings.SingleOrDefault(r => r.Season == g.Key)?.Rating,
                withEpisodes ? episodes.Select(Episode).ToList() : null);
        }).ToList();
        var episodeIds = t.Episodes.Select(e => e.Id).ToHashSet();
        var states = profiles.Ids.Select(p =>
        {
            var watched = t.ViewingsOf(p).Where(v => v.Outcome == "watched").ToList();
            return new ScreenProfileStateDto(p, profiles.Names[p], t.StateFor(p), watched.Count > 0, watched.Count, t.LastRatingOf(p),
                watched.Max(v => v.FinishedOn));
        }).ToList();
        var main = states.FirstOrDefault() ?? new ScreenProfileStateDto(Guid.Empty, "", t.State, false, 0, null, null);
        int Rank(Guid profileId) => profiles.Ids.IndexOf(profileId) is var i and >= 0 ? i : int.MaxValue;
        return new ScreenTitleDto(
            t.Id, t.Kind, t.Title, t.Year, t.DurationMinutes, t.Production, t.Genres.ToList(), t.Notes, t.Summary, t.SummaryFromTmdb, main.State,
            t.NotWantedReason, t.SuggestedOn, t.SuggestionReason, t.SuggestedFor.OrderBy(Rank).ToList(), main.LastRating, main.WatchCount,
            t.Episodes.Count, seasons.Sum(s => s.Seen), t.NextEpisode is { } next ? Episode(next) : null, t.CurrentViewing?.StartedOn,
            main.LastFinishedOn, t.HasImage,
            new ScreenPublicRatingsDto(t.TmdbId, t.ImdbId, t.TmdbRating, t.TmdbVotes, t.ImdbRating, t.ImdbVotes, t.RottenTomatoes, t.Metacritic,
                t.RatingsCheckedAt),
            seasons,
            t.OrderedViewings.Select(v => new ScreenViewingDto(v.Id, v.Outcome, v.StartedOn, v.FinishedOn,
                v.Viewers.OrderBy(r => Rank(r.MemberProfileId)).Select(r => new ScreenViewerDto(r.MemberProfileId, r.Rating, r.Review)).ToList(),
                v.AbandonReason, v.Ticks.Count(k => episodeIds.Contains(k.EpisodeId)),
                v.SeasonRatings.OrderBy(r => r.Season).Select(r => new ScreenSeasonRatingDto(r.Season, r.Rating)).ToList())).ToList(),
            states,
            t.UpdatedAt);
    }
}

/// <summary>
/// The household's films and series (ADR 0025), shared by the endpoints and the assistant tools; rules in
/// <see cref="ScreenTitle"/>. A null result means "not in this household".
/// </summary>
public sealed class ScreenLibrary(LifeOSDbContext db, ScreenImageStorage images, IRemoteImageSource remoteImages, ScreenProfiles profiles,
    IPublicRatingsSource publicRatings, TimeProvider clock, ILogger<ScreenLibrary> logger)
{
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
        var titles = await db.ScreenTitles.Where(t => t.HouseholdId == householdId
            && (kind == null || t.Kind == kind) && (production == null || t.Production == production)).ToListAsync(ct);
        var words = Normalize(query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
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
                .Where(t =>
                {
                    if (words.Length == 0) return true;
                    var text = Normalize(string.Join(' ', [t.Title, .. t.Genres]));
                    return words.All(text.Contains);
                });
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
            var found = await db.ScreenTitles.Where(t => t.HouseholdId == householdId && wanted.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
            var results = new List<ScreenRefreshResultDto>();
            foreach (var id in wanted)
                results.Add(found.TryGetValue(id, out var title)
                    ? await RefreshOneAsync(title, force, onlyMissingSummary, recent, ct)
                    : new ScreenRefreshResultDto(id, null, "notfound", "Titre introuvable dans ton foyer.", false, null));
            return results;
        }
        var titles = await db.ScreenTitles.Where(t => t.HouseholdId == householdId
                && (!onlyMissingSummary || t.Summary == null)
                && (force || t.RatingsCheckedAt == null || t.RatingsCheckedAt < recent))
            .OrderBy(t => t.RatingsCheckedAt != null).ThenBy(t => t.RatingsCheckedAt).ThenBy(t => t.CreatedAt).Take(MaxBatchRefresh).ToListAsync(ct);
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
                : Line("ok", result.Tmdb is null ? "TMDB n'a rien trouvé : donnez le bon tmdbId avec refresh_screen_ratings." : null,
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
        var titles = await db.ScreenTitles.Where(t => t.RatingsCheckedAt == null || t.RatingsCheckedAt < stale)
            .OrderBy(t => t.RatingsCheckedAt != null).ThenBy(t => t.RatingsCheckedAt).ThenBy(t => t.CreatedAt).Take(max).ToListAsync(ct);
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
        if (!title.HasImage && result.Tmdb?.PosterUrl is { } poster)
        {
            try
            {
                var image = await remoteImages.DownloadAsync(poster, ct);
                using var content = new MemoryStream(image.Bytes);
                await images.ReplaceImageAsync(content, image.Bytes.Length, image.ContentType, null,
                    stored => title.SetImage(stored.FileName, stored.ContentType), () => db.SaveChangesAsync(ct), logger, ct);
            }
            catch (Exception e) when (e is ArgumentException or HttpRequestException or IOException
                || (e is TaskCanceledException && !ct.IsCancellationRequested))
            {
                logger.LogWarning(e, "Affiche TMDB non récupérée pour le titre {TitleId}.", title.Id);
            }
        }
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

    /// <summary>Lower case, without accents, apostrophes and punctuation as spaces.</summary>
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
        db.ScreenTitles.SingleOrDefaultAsync(t => t.Id == id && t.HouseholdId == householdId, ct);
}
