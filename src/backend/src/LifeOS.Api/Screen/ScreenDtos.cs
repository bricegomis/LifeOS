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
