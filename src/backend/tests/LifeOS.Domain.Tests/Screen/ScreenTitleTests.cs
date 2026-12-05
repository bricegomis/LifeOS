using LifeOS.Domain.Screen;

namespace LifeOS.Domain.Tests.Screen;

public sealed class ScreenTitleTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 29);
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Mia = Guid.NewGuid();
    private static readonly Guid Leo = Guid.NewGuid();

    private static List<ViewerInput> By(Guid profile, int? rating = null, string? review = null) => [new(profile, rating, review)];

    private static ScreenTitle Series(string production = "running")
    {
        var title = ScreenTitle.Create(Guid.NewGuid(), "series", " Severance ", 2022, null, production, ["SF", "sf"], null, Now);
        title.AddSeason(3, Now);
        title.AddSeason(2, Now);
        return title;
    }

    private static ScreenTitle Film() =>
        ScreenTitle.Create(Guid.NewGuid(), "film", "Perfect Days", 2023, 124, null, ["Drame"], null, Now);

    private static Guid Episode(ScreenTitle title, int season, int number) =>
        title.Episodes.Single(e => e.Season == season && e.Number == number).Id;

    [Fact]
    public void A_title_is_cleaned_and_its_kind_decides_what_it_holds()
    {
        var series = Series();
        Assert.Equal(("Severance", "towatch", "running"), (series.Title, series.State, series.Production));
        Assert.Equal(["SF"], series.Genres);
        Assert.Equal([1, 1, 1, 2, 2], series.OrderedEpisodes.Select(e => e.Season));
        Assert.Equal(Episode(series, 1, 1), series.NextEpisode!.Id);

        var film = Film();
        Assert.Equal((124, (string?)null), (film.DurationMinutes, film.Production));
        Assert.Null(film.NextEpisode);
        Assert.Throws<ArgumentException>(() => film.AddSeason(3, Now));
        Assert.Throws<ArgumentException>(() => ScreenTitle.Create(Guid.NewGuid(), "film", "X", null, null, "ended", null, null, Now));
        Assert.Throws<ArgumentException>(() => ScreenTitle.Create(Guid.NewGuid(), "series", "X", null, 50, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => ScreenTitle.Create(Guid.NewGuid(), "book", "X", null, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => ScreenTitle.Create(Guid.NewGuid(), "series", "X", null, null, "paused", null, null, Now));
    }

    [Fact]
    public void Ticking_starts_a_viewing_and_a_running_series_seen_to_the_last_episode_is_up_to_date()
    {
        var title = Series();
        title.MarkNotWanted("Bof", Now);
        title.Tick([Episode(title, 1, 1)], new DateOnly(2026, 11, 20), Me, Today, Now);
        Assert.Equal(("watching", false), (title.State, title.NotWanted));
        Assert.Equal(new DateOnly(2026, 11, 20), title.CurrentViewing!.StartedOn);
        Assert.Equal(Episode(title, 1, 2), title.NextEpisode!.Id);

        title.TickUpTo(Episode(title, 2, 2), null, Me, Today, Now);
        Assert.Equal(5, title.CurrentViewing!.Ticks.Count);
        Assert.Equal("uptodate", title.State);

        // A new season brings it back to « en cours ».
        title.UpsertEpisodes(3, [new EpisodeInfo(1, "Retour", new DateOnly(2027, 1, 10)), new EpisodeInfo(2, null, null)], Now);
        Assert.Equal(("watching", 3, 1), (title.State, title.NextEpisode!.Season, title.NextEpisode.Number));
        title.UpsertEpisodes(3, [new EpisodeInfo(1, "Le retour", null)], Now);
        Assert.Equal(("Le retour", (DateOnly?)null), (title.NextEpisode!.Title, title.NextEpisode.AiredOn));

        title.Untick(Episode(title, 2, 2), Now);
        Assert.Equal(Episode(title, 2, 2), title.NextEpisode!.Id);
        Assert.Throws<ArgumentException>(() => title.Tick([Episode(title, 2, 2)], Today.AddDays(1), Me, Today, Now));
        Assert.Throws<ArgumentException>(() => title.Tick([Episode(title, 2, 2)], new DateOnly(2026, 11, 1), Me, Today, Now));
    }

    [Fact]
    public void An_ended_or_cancelled_series_is_never_up_to_date()
    {
        foreach (var production in new[] { "ended", "cancelled" })
        {
            var title = Series(production);
            title.TickUpTo(Episode(title, 2, 2), null, Me, Today, Now);
            Assert.Equal("watching", title.State);
            Assert.Null(title.NextEpisode);
        }
    }

    [Fact]
    public void Season_ratings_and_ticks_belong_to_a_viewing_and_watching_again_starts_from_zero()
    {
        var title = Series("ended");
        Assert.Throws<ArgumentException>(() => title.RateSeason(1, 8, Now));
        title.TickUpTo(Episode(title, 2, 2), new DateOnly(2026, 10, 1), Me, Today, Now);
        title.RateSeason(1, 9, Now);
        title.RateSeason(2, 0, Now);
        Assert.Throws<ArgumentException>(() => title.RateSeason(4, 5, Now));
        Assert.Throws<ArgumentException>(() => title.RateSeason(1, 11, Now));
        title.Finish(new DateOnly(2026, 11, 1), By(Me, 8, " Top "), Today, Now);
        Assert.Equal(("watched", (int?)8), (title.State, title.LastRatingOf(Me)));
        Assert.Throws<ArgumentException>(() => title.Tick([Episode(title, 1, 1)], null, Me, Today, Now));
        Assert.Throws<ArgumentException>(() => title.Untick(Episode(title, 1, 1), Now));

        // The last viewing still takes a season rating.
        title.RateSeason(2, 4, Now);
        Assert.Equal(4, title.LastViewing!.SeasonRatings.Single(r => r.Season == 2).Rating);

        Assert.Throws<ArgumentException>(() => title.StartViewing(new DateOnly(2026, 10, 15), Me, Today, Now));
        title.StartViewing(null, Me, Today, Now);
        Assert.Equal(("watching", 0, 2), (title.State, title.CurrentViewing!.Ticks.Count, title.Viewings.Count));
        Assert.Equal(5, title.Viewings.First().Ticks.Count);
        Assert.Equal(Episode(title, 1, 1), title.NextEpisode!.Id);
    }

    [Fact]
    public void An_abandoned_series_is_resumed_with_its_ticks_and_removing_a_season_drops_its_ticks_and_ratings()
    {
        var title = Series();
        title.TickUpTo(Episode(title, 1, 3), new DateOnly(2026, 11, 2), Me, Today, Now);
        title.RateSeason(1, 7, Now);
        title.Abandon(null, [Me], " Trop lent ", Today, Now);
        Assert.Equal(("abandoned", "Trop lent"), (title.State, title.LastViewing!.AbandonReason));
        Assert.Throws<ArgumentException>(() => title.Tick([Episode(title, 2, 1)], null, Me, Today, Now));
        Assert.Throws<ArgumentException>(() => title.MarkNotWanted(null, Now));

        title.Resume(Now);
        Assert.Equal(("watching", 3, (string?)null), (title.State, title.CurrentViewing!.Ticks.Count, title.CurrentViewing.AbandonReason));
        Assert.Throws<ArgumentException>(() => title.Resume(Now));

        title.RemoveSeason(1, Now);
        Assert.Empty(title.CurrentViewing!.Ticks);
        Assert.Empty(title.CurrentViewing.SeasonRatings);
        Assert.Equal([2, 2], title.Episodes.Select(e => e.Season));
        Assert.Throws<ArgumentException>(() => title.RemoveSeason(1, Now));
        Assert.Equal(3, title.AddSeason(4, Now));
    }

    [Fact]
    public void A_film_is_seen_abandoned_or_seen_again_with_one_viewing_each_time()
    {
        var film = Film();
        film.Suggest("Un film court pour un soir de semaine.", [Me], Today, Now);
        Assert.Equal("suggested", film.State);
        film.Abandon(null, [Me], "Pas le moment", Today, Now);
        Assert.Equal(("abandoned", (DateOnly?)null), (film.State, film.SuggestedOn));
        Assert.Throws<ArgumentException>(() => film.Resume(Now));
        film.Finish(null, By(Me, 9, null), Today, Now);
        film.Finish(null, By(Me, 0, "Moins bien"), Today, Now);
        Assert.Equal(("watched", (int?)0, 3), (film.State, film.LastRatingOf(Me), film.Viewings.Count));
        Assert.Throws<ArgumentException>(() => film.Finish(null, By(Me, 12, null), Today, Now));
        Assert.Throws<ArgumentException>(() => film.Finish(Today.AddDays(1), By(Me, null, null), Today, Now));
        Assert.Throws<ArgumentException>(() => film.StartViewing(null, Me, Today, Now));
    }

    [Fact]
    public void A_suggestion_is_accepted_or_refused_and_never_made_for_a_title_set_aside_or_started()
    {
        var film = Film();
        Assert.Throws<ArgumentException>(() => film.Suggest(" ", [Me], Today, Now));
        Assert.Throws<ArgumentException>(() => film.AcceptSuggestion(Now));
        film.Suggest(" Palme d'or. ", [Me], Today, Now);
        Assert.Equal(("suggested", "Palme d'or.", (DateOnly?)Today), (film.State, film.SuggestionReason, film.SuggestedOn));
        film.AcceptSuggestion(Now);
        Assert.Equal(("towatch", "Palme d'or."), (film.State, film.SuggestionReason));

        film.Suggest("Encore", [Me], Today, Now);
        film.MarkNotWanted("Pas mon genre", Now);
        Assert.Equal(("notwanted", (DateOnly?)null), (film.State, film.SuggestedOn));
        Assert.Throws<ArgumentException>(() => film.Suggest("Encore", [Me], Today, Now));
        film.ClearNotWanted(Now);
        Assert.Equal("towatch", film.State);

        var seen = Film();
        seen.AddPastViewing("watched", null, null, By(Me, null, null), null, false, Today, Now);
        Assert.Throws<ArgumentException>(() => seen.Suggest("Déjà vu", [Me], Today, Now));
    }

    [Fact]
    public void A_past_viewing_may_tick_every_episode_and_is_corrected_or_removed()
    {
        var title = Series("ended");
        var viewing = title.AddPastViewing("watched", null, new DateOnly(2020, 1, 1), By(Me, 9, "Culte"), null, true, Today, Now);
        Assert.Equal(("watched", 5), (title.State, viewing.Ticks.Count));
        Assert.All(viewing.Ticks, t => Assert.Equal(new DateOnly(2020, 1, 1), t.WatchedOn));
        Assert.Throws<ArgumentException>(() => title.AddPastViewing("watching", null, null, By(Me, null, null), null, false, Today, Now));
        Assert.Throws<ArgumentException>(() => title.AddPastViewing("abandoned", null, null, By(Me, 5, null), null, false, Today, Now));
        Assert.Throws<ArgumentException>(() => Film().AddPastViewing("watched", null, null, By(Me, null, null), null, true, Today, Now));

        title.UpdateViewing(viewing.Id, new DateOnly(2019, 12, 1), new DateOnly(2020, 1, 1), null, By(Me, 10, null), Today, Now);
        Assert.Equal(10, title.LastRatingOf(Me));
        Assert.Throws<ArgumentException>(() => title.UpdateViewing(viewing.Id, new DateOnly(2020, 2, 1), new DateOnly(2020, 1, 1), null, By(Me, null, null), Today, Now));
        title.RemoveViewing(viewing.Id, Now);
        Assert.Equal("towatch", title.State);
    }

    [Fact]
    public void Episodes_are_limited_and_numbered_once_per_season()
    {
        var title = Series();
        Assert.Throws<ArgumentException>(() => title.AddSeason(0, Now));
        Assert.Throws<ArgumentException>(() => title.AddSeason(ScreenTitle.MaxEpisodesPerSeason + 1, Now));
        Assert.Throws<ArgumentException>(() => title.UpsertEpisodes(1, [new EpisodeInfo(1, null, null), new EpisodeInfo(1, null, null)], Now));
        Assert.Throws<ArgumentException>(() => title.UpsertEpisodes(0, [new EpisodeInfo(1, null, null)], Now));
        Assert.Throws<ArgumentException>(() => title.UpsertEpisodes(1, [], Now));
        var episode = Episode(title, 1, 2);
        title.Tick([episode], null, Me, Today, Now);
        title.UpdateEpisode(episode, " Half Loop ", null, Now);
        Assert.Equal("Half Loop", title.Episodes.Single(e => e.Id == episode).Title);
        title.RemoveEpisode(episode, Now);
        Assert.Empty(title.CurrentViewing!.Ticks);
        Assert.Throws<ArgumentException>(() => title.RemoveEpisode(episode, Now));
    }

    [Fact]
    public void A_film_seen_together_keeps_each_profiles_rating_and_state()
    {
        var film = Film();
        film.Finish(new DateOnly(2026, 11, 20), [new(Me, 7, null), new(Mia, 10, " Trop bien ")], Today, Now);
        Assert.Equal(("watched", "watched", "towatch"), (film.StateFor(Me), film.StateFor(Mia), film.StateFor(Leo)));
        Assert.Equal(((int?)7, (int?)10, (int?)null), (film.LastRatingOf(Me), film.LastRatingOf(Mia), film.LastRatingOf(Leo)));
        Assert.Equal("Trop bien", film.LastViewing!.ViewerOf(Mia)!.Review);
        Assert.Throws<ArgumentException>(() => film.Finish(null, [new(Me, null, null), new(Me, null, null)], Today, Now));
        Assert.Throws<ArgumentException>(() => film.Finish(null, [], Today, Now));
        Assert.Throws<ArgumentException>(() => film.AddPastViewing("abandoned", null, null, By(Leo, 5), null, false, Today, Now));

        // The quick « Vu » marks only who never saw it; undoing it takes them out, and an empty viewing goes.
        film.MarkSeen([Mia, Leo], Today, Now);
        Assert.Equal([Leo], film.LastViewing!.Viewers.Select(v => v.MemberProfileId));
        Assert.Throws<ArgumentException>(() => film.MarkSeen([Me, Mia, Leo], Today, Now));
        film.UnmarkSeen([Leo], Now);
        Assert.Equal((1, "towatch"), (film.Viewings.Count, film.StateFor(Leo)));
        film.UnmarkSeen([Mia], Now);
        Assert.Equal((1, "watched", "towatch"), (film.Viewings.Count, film.StateFor(Me), film.StateFor(Mia)));
        Assert.Throws<ArgumentException>(() => film.UnmarkSeen([Leo], Now));

        // Correcting the viewers replaces the list and keeps the ratings of those given.
        var viewing = film.LastViewing!;
        film.UpdateViewing(viewing.Id, viewing.StartedOn, viewing.FinishedOn, null, [new(Me, 8, null), new(Leo, 6, null)], Today, Now);
        Assert.Equal(((int?)8, (int?)6, false), (film.LastRatingOf(Me), film.LastRatingOf(Leo), film.SeenBy(Mia)));
    }

    [Fact]
    public void A_series_is_followed_by_one_profile_and_marks_and_suggestions_are_for_the_household()
    {
        var title = Series();
        title.Tick([Episode(title, 1, 1)], null, Me, Today, Now);
        Assert.Equal(("watching", "towatch"), (title.StateFor(Me), title.StateFor(Mia)));
        Assert.Throws<ArgumentException>(() => title.Finish(null, [new(Me, null, null), new(Mia, null, null)], Today, Now));
        Assert.Throws<ArgumentException>(() => title.MarkSeen([Mia], Today, Now));

        var film = Film();
        Assert.Throws<ArgumentException>(() => film.Suggest("Pour les enfants", [], Today, Now));
        film.Suggest("Pour les enfants", [Mia, Leo, Mia], Today, Now);
        Assert.Equal([Mia, Leo], film.SuggestedFor);
        Assert.Equal(("suggested", "suggested"), (film.StateFor(Me), film.StateFor(Mia)));
        film.MarkNotWanted(null, Now);
        Assert.Equal(("notwanted", "notwanted"), (film.StateFor(Me), film.StateFor(Leo)));
    }
}
