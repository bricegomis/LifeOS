using LifeOS.Domain.VideoGames;

namespace LifeOS.Domain.Tests.VideoGames;

/// <summary>ADR 0042: a video game's states, play time and progress, and ratings per profile.</summary>
public sealed class VideoGameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 21);
    private static readonly Guid Household = Guid.NewGuid();

    private static VideoGame Game(string state = "toplay", string title = "Hades") => VideoGame.Create(Household, title, state, Now);

    [Fact]
    public void A_game_starts_to_play_wanted_or_not_wanted_and_a_suggestion_gives_its_reason()
    {
        Assert.Equal("toplay", VideoGame.Create(Household, " Hades ", "", Now).State);
        Assert.Equal("Hades", Game().Title);
        Assert.Throws<ArgumentException>(() => VideoGame.Create(Household, "Hades", "done", Now));
        Assert.Throws<ArgumentException>(() => VideoGame.Create(Household, " ", "toplay", Now));

        var suggested = VideoGame.CreateSuggested(Household, "Kirby", "Coop à deux.", Today, Now);
        Assert.Equal(("suggested", Today, "Coop à deux."), (suggested.State, suggested.SuggestedOn, suggested.SuggestionReason));
        Assert.Throws<ArgumentException>(() => VideoGame.CreateSuggested(Household, "Kirby", " ", Today, Now));
    }

    [Fact]
    public void States_follow_the_allowed_passages()
    {
        var game = Game("wanted");
        game.SetVeryWanted(true, Now);
        game.MarkToPlay(Now);
        Assert.Equal(("toplay", false), (game.State, game.VeryWanted));
        Assert.Throws<ArgumentException>(() => game.SetVeryWanted(true, Now));
        Assert.Throws<ArgumentException>(() => game.MarkWanted(Now));
        Assert.Throws<ArgumentException>(() => game.MarkNotWanted(null, Now));
        Assert.Throws<ArgumentException>(() => game.Drop(null, Now));

        game.Start(Now);
        Assert.Equal(("playing", 0), (game.State, game.Progress));
        Assert.Throws<ArgumentException>(() => game.Start(Now));
        game.Drop(" Trop dur ", Now);
        Assert.Equal(("dropped", "Trop dur"), (game.State, game.DroppedReason));
        game.Start(Now);
        Assert.Null(game.DroppedReason);
        game.Finish(Today, Now);
        Assert.Equal(("done", 100, Today), (game.State, game.Progress, game.LastPlayedOn));
        Assert.Equal([Today], game.FinishedOn);
        Assert.Throws<ArgumentException>(() => game.Finish(Today, Now));

        game.Start(Now);
        Assert.Equal(0, game.Progress);
        game.Finish(Today, Now);
        Assert.Equal([Today], game.FinishedOn);

        var fromList = Game();
        fromList.Finish(Today, Now);
        Assert.Equal("done", fromList.State);
        Assert.Throws<ArgumentException>(() => Game("wanted").Start(Now));
        Assert.Throws<ArgumentException>(() => Game("notwanted").Finish(Today, Now));
    }

    [Fact]
    public void A_suggestion_is_accepted_into_wishes_or_set_aside_and_can_come_back()
    {
        var suggested = VideoGame.CreateSuggested(Household, "Overcooked", "Jouable à quatre.", Today, Now);
        Assert.Throws<ArgumentException>(() => suggested.Rate(Guid.NewGuid(), 8, null, Now));
        suggested.MarkNotWanted("Trop stressant", Now);
        Assert.Equal(("notwanted", (DateOnly?)null, "Jouable à quatre."), (suggested.State, suggested.SuggestedOn, suggested.SuggestionReason));
        Assert.Throws<ArgumentException>(() => suggested.AcceptSuggestion(Now));
        suggested.MarkWanted(Now);
        Assert.Null(suggested.NotWantedReason);
        suggested.Suggest("Finalement oui.", Today, Now);
        suggested.AcceptSuggestion(Now);
        Assert.Equal("wanted", suggested.State);
        Assert.Throws<ArgumentException>(() => Game().Suggest("Déjà là", Today, Now));
        Assert.Throws<ArgumentException>(() => Game("wanted").Suggest(" ", Today, Now));
    }

    [Fact]
    public void Play_time_and_progress_are_typed_for_a_game_of_the_library_only()
    {
        var game = Game();
        game.Start(Now);
        game.UpdateProgress(142.46m, 65, Today, null, Today, Now);
        Assert.Equal((142.5m, 65, Today), (game.HoursPlayed, game.Progress, game.LastPlayedOn));
        game.UpdateProgress(null, null, null, [Today.AddDays(-30), Today.AddDays(-30), Today.AddDays(-400)], Today, Now);
        Assert.Equal((null, null), (game.HoursPlayed, game.Progress));
        Assert.Equal([Today.AddDays(-400), Today.AddDays(-30)], game.FinishedOn);

        Assert.Throws<ArgumentException>(() => game.UpdateProgress(-1, null, null, null, Today, Now));
        Assert.Throws<ArgumentException>(() => game.UpdateProgress(1, 101, null, null, Today, Now));
        Assert.Throws<ArgumentException>(() => game.UpdateProgress(1, 10, Today.AddDays(1), null, Today, Now));
        Assert.Throws<ArgumentException>(() => game.UpdateProgress(1, 10, null, [Today.AddDays(1)], Today, Now));
        Assert.Throws<ArgumentException>(() => Game("wanted").UpdateProgress(1, 10, null, null, Today, Now));
    }

    [Fact]
    public void The_card_keeps_listed_platforms_and_modes_in_order_and_free_genres()
    {
        var game = Game();
        game.Update(" Hades ", 2020, "Supergiant", null, ["Switch", "pc", "pc"], [" Action ", "action", "Roguelike"], 1, 1, ["solo"], 12,
            "Fuir les Enfers.", null, Now);
        Assert.Equal(["pc", "switch"], game.PlatformCodes);
        Assert.Equal(["Action", "Roguelike"], game.Genres);
        Assert.Equal((12, false), (game.Pegi, game.IsMultiplayer));
        game.Update("Hades", null, null, null, null, null, null, 2, ["coop-local"], null, null, null, Now);
        Assert.True(game.IsMultiplayer);

        Assert.Throws<ArgumentException>(() => game.Update("Hades", null, null, null, ["atari"], null, null, null, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Hades", null, null, null, null, null, null, null, ["boss-rush"], null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Hades", null, null, null, null, null, null, null, null, 13, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Hades", null, null, null, null, null, 4, 2, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Hades", 1900, null, null, null, null, null, null, null, null, null, null, Now));
    }

    [Fact]
    public void Each_profile_has_one_current_rating_and_zero_is_a_rating()
    {
        var game = Game();
        var moi = Guid.NewGuid();
        var mia = Guid.NewGuid();
        game.Rate(moi, 10, " Génial ", Now);
        game.Rate(mia, 0, null, Now);
        Assert.Equal(5m, game.Mean);
        Assert.Equal(0, game.RatingOf(mia));
        game.Rate(mia, 9, null, Now);
        Assert.Equal(9.5m, game.Mean);
        Assert.True(game.LovedBy([moi, mia]));
        Assert.False(game.LovedBy([moi, mia, Guid.NewGuid()]));
        game.Rate(moi, null, "Seulement un avis", Now);
        Assert.Equal(9m, game.Mean);
        game.Rate(mia, null, null, Now);
        Assert.Single(game.Ratings);
        Assert.Throws<ArgumentException>(() => game.Rate(moi, 11, null, Now));
    }

    [Fact]
    public void The_cover_must_be_a_supported_image()
    {
        var game = Game();
        game.SetImage("a.jpg", "image/jpeg");
        Assert.True(game.HasImage);
        Assert.Throws<ArgumentException>(() => game.SetImage("a.gif", "image/gif"));
        game.RemoveImage();
        Assert.False(game.HasImage);
    }

    private static readonly IgdbFacts HadesFacts = new(113112, "https://www.igdb.com/games/hades", 88, 1200, 93, 2020, "Supergiant Games", "Supergiant Games",
        ["Roguelike", "Action"], ["pc", "switch", "atari"], ["solo"], 1, 1, "Fuis les Enfers.");

    [Fact]
    public void IGDB_fills_only_the_empty_fields_and_a_new_title_forgets_the_match()
    {
        var game = Game();
        game.Update("Hades", null, "Moi", null, ["ps5"], null, null, null, null, null, null, null, Now);
        game.ApplyIgdb(HadesFacts);
        game.MarkIgdbChecked(Now);
        Assert.Equal((113112, 88, 1200, 93), (game.IgdbId, game.IgdbRating, game.IgdbVotes, game.IgdbCriticRating));
        Assert.Equal(("Moi", "Supergiant Games", 2020, "Fuis les Enfers."), (game.Developer, game.Publisher, game.Year, game.Description));
        Assert.Equal(["ps5"], game.PlatformCodes);
        Assert.Equal(["Roguelike", "Action"], game.Genres);
        Assert.Equal(["solo"], game.ModeCodes);
        Assert.Equal((1, 1), (game.MinPlayers, game.MaxPlayers));

        var other = Game(title: "Hollow Knight");
        other.ApplyIgdb(HadesFacts);
        Assert.Equal(["pc", "switch"], other.PlatformCodes);

        game.Update("Hades II", null, null, null, null, null, null, null, null, null, null, null, Now);
        Assert.Equal((null, null, null), (game.IgdbId, game.IgdbRating, game.IgdbCheckedAt));
    }

    [Fact]
    public void IGDB_not_found_keeps_the_card_and_a_fix_by_hand_resets_the_ratings()
    {
        var game = Game();
        game.ApplyIgdb(IgdbFacts.NotFound);
        Assert.Null(game.IgdbId);
        game.ApplyIgdb(HadesFacts);
        game.MarkIgdbChecked(Now);
        game.MatchIgdb(113112);
        Assert.Equal((88, true), (game.IgdbRating, game.IgdbCheckedAt is null));
        game.MatchIgdb(7);
        Assert.Equal((7, null, null), (game.IgdbId, game.IgdbRating, game.IgdbUrl));
        Assert.Throws<ArgumentException>(() => game.MatchIgdb(0));
        Assert.Throws<ArgumentException>(() => game.ApplyIgdb(HadesFacts with { Rating = 101 }));
    }
}
