using LifeOS.Domain.Screen;

namespace LifeOS.Domain.Tests.Screen;

/// <summary>ADR 0027: what the rating sites answered is kept per site, and a new title or year is matched again.</summary>
public sealed class ScreenPublicRatingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);

    private static ScreenTitle Film() =>
        ScreenTitle.Create(Guid.NewGuid(), "film", "Perfect Days", 2023, 124, null, ["Drame"], null, Now);

    [Fact]
    public void Each_site_fills_its_own_ratings_and_the_title_is_checked_only_when_asked()
    {
        var film = Film();
        Assert.Null(film.RatingsCheckedAt);

        film.ApplyTmdb(976893, "tt27503384", 7.84m, 812);
        Assert.Equal((976893, "tt27503384", 7.8m, 812), (film.TmdbId, film.ImdbId, film.TmdbRating, film.TmdbVotes));
        Assert.Null(film.RatingsCheckedAt);

        film.ApplyOmdb(null, 7.9m, 45210, 96, 80);
        Assert.Equal(("tt27503384", 7.9m, 45210, 96, 80), (film.ImdbId, film.ImdbRating, film.ImdbVotes, film.RottenTomatoes, film.Metacritic));

        film.MarkRatingsChecked(Now);
        Assert.Equal(Now, film.RatingsCheckedAt);

        // A site that no longer has a rating clears it; the user's data is untouched.
        film.ApplyOmdb(null, null, null, null, null);
        Assert.Equal(((decimal?)null, (int?)null, 7.8m), (film.ImdbRating, film.RottenTomatoes, film.TmdbRating));
        Assert.Equal("tt27503384", film.ImdbId);
    }

    [Fact]
    public void Ratings_out_of_their_scale_and_malformed_ids_are_refused()
    {
        var film = Film();
        Assert.Throws<ArgumentException>(() => film.ApplyTmdb(0, null, 5, 1));
        Assert.Throws<ArgumentException>(() => film.ApplyTmdb(1, null, 11, 1));
        Assert.Throws<ArgumentException>(() => film.ApplyTmdb(1, "nm123", 5, 1));
        Assert.Throws<ArgumentException>(() => film.ApplyOmdb(null, -1, null, null, null));
        Assert.Throws<ArgumentException>(() => film.ApplyOmdb(null, null, null, 101, null));
        Assert.Throws<ArgumentException>(() => film.ApplyOmdb(null, null, null, null, 120));
        Assert.Throws<ArgumentException>(() => film.MatchTmdb(0));
    }

    [Fact]
    public void A_new_title_or_year_or_a_match_by_hand_is_looked_up_again()
    {
        var film = Film();
        film.ApplyTmdb(976893, "tt27503384", 7.8m, 812);
        film.MarkRatingsChecked(Now);

        film.Update("Perfect Days", 2023, 125, null, ["Drame"], "Revoir en VO", Now);
        Assert.Equal((976893, (DateTimeOffset?)Now), (film.TmdbId, film.RatingsCheckedAt));

        film.Update("Perfect Days", 2024, 125, null, ["Drame"], null, Now);
        Assert.Equal(((int?)null, (string?)null, (DateTimeOffset?)null), (film.TmdbId, film.ImdbId, film.RatingsCheckedAt));
        Assert.Equal(7.8m, film.TmdbRating); // shown until the next answer

        film.ApplyTmdb(976893, "tt27503384", 7.8m, 812);
        film.MarkRatingsChecked(Now);
        film.MatchTmdb(12345);
        Assert.Equal((12345, (string?)null, (DateTimeOffset?)null), (film.TmdbId, film.ImdbId, film.RatingsCheckedAt));
    }

    [Fact]
    public void Tmdb_summary_fills_an_empty_one_is_refreshed_and_never_replaces_a_written_one()
    {
        var film = Film();
        film.ApplyTmdbSummary("  Hirayama nettoie les toilettes de Tokyo.  ");
        Assert.Equal(("Hirayama nettoie les toilettes de Tokyo.", true), (film.Summary, film.SummaryFromTmdb));
        film.ApplyTmdbSummary("Nouveau synopsis.");
        Assert.Equal("Nouveau synopsis.", film.Summary);

        // A lost match drops TMDB's summary.
        film.Update("Perfect Days", 2024, 124, null, ["Drame"], null, Now);
        Assert.Equal(((string?)null, false), (film.Summary, film.SummaryFromTmdb));

        film.SetSummary("Écrit à la main.", Now);
        film.ApplyTmdbSummary("Synopsis TMDB.");
        film.Update("Perfect Days", 2025, 124, null, ["Drame"], null, Now);
        Assert.Equal(("Écrit à la main.", false), (film.Summary, film.SummaryFromTmdb));

        film.SetSummary(" ", Now);
        Assert.Null(film.Summary);
        film.ApplyTmdbSummary("Synopsis TMDB.");
        Assert.Equal(("Synopsis TMDB.", true), (film.Summary, film.SummaryFromTmdb));
        Assert.Throws<ArgumentException>(() => film.SetSummary(new string('a', ScreenTitle.MaxSummaryLength + 1), Now));
    }
}
