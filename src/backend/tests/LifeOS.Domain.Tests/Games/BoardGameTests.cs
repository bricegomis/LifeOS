using LifeOS.Domain.Games;

namespace LifeOS.Domain.Tests.Games;

/// <summary>ADR 0029: a board game's states, extensions, ratings per profile and BoardGameGeek facts.</summary>
public sealed class BoardGameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly Guid Household = Guid.NewGuid();

    private static BoardGame Game(string state = "home", string name = "Azul") => BoardGame.Create(Household, name, state, Now);

    [Fact]
    public void A_game_starts_at_home_wanted_or_not_wanted_and_a_suggestion_gives_its_reason()
    {
        Assert.Equal("home", BoardGame.Create(Household, " Azul ", "", Now).State);
        Assert.Equal("Azul", Game().Name);
        Assert.Throws<ArgumentException>(() => BoardGame.Create(Household, "Azul", "gone", Now));
        Assert.Throws<ArgumentException>(() => BoardGame.Create(Household, " ", "home", Now));

        var suggested = BoardGame.CreateSuggested(Household, "Cascadia", "Tu aimes Azul.", Today, Now);
        Assert.Equal(("suggested", Today, "Tu aimes Azul."), (suggested.State, suggested.SuggestedOn, suggested.SuggestionReason));
        Assert.Throws<ArgumentException>(() => BoardGame.CreateSuggested(Household, "Cascadia", " ", Today, Now));
    }

    [Fact]
    public void States_follow_the_allowed_passages()
    {
        var wanted = Game("wanted");
        wanted.SetVeryWanted(true, Now);
        Assert.True(wanted.VeryWanted);
        wanted.MarkHome(Now);
        Assert.Equal("home", wanted.State);
        Assert.False(wanted.VeryWanted);
        Assert.Throws<ArgumentException>(() => wanted.SetVeryWanted(true, Now));
        Assert.Throws<ArgumentException>(() => wanted.MarkWanted(Now));
        Assert.Throws<ArgumentException>(() => wanted.MarkNotWanted(null, Now));
        Assert.Throws<ArgumentException>(() => wanted.MarkGone(Today.AddDays(1), null, Today, Now));

        wanted.MarkGone(Today, " Donné à Lucie ", Today, Now);
        Assert.Equal(("gone", Today, "Donné à Lucie"), (wanted.State, wanted.GoneOn, wanted.GoneReason));
        wanted.MarkHome(Now);
        Assert.Null(wanted.GoneOn);

        var suggested = BoardGame.CreateSuggested(Household, "Harmonies", "Court et joli.", Today, Now);
        suggested.MarkNotWanted("Trop proche de Cascadia", Now);
        Assert.Equal(("notwanted", (DateOnly?)null, "Court et joli."), (suggested.State, suggested.SuggestedOn, suggested.SuggestionReason));
        Assert.Throws<ArgumentException>(() => suggested.AcceptSuggestion(Now));
        suggested.MarkWanted(Now);
        Assert.Null(suggested.NotWantedReason);
        suggested.Suggest("Finalement oui.", Today, Now);
        suggested.AcceptSuggestion(Now);
        Assert.Equal("wanted", suggested.State);
        Assert.Throws<ArgumentException>(() => Game().Suggest("Déjà là", Today, Now));
    }

    [Fact]
    public void Each_profile_has_one_current_rating_and_zero_is_a_rating()
    {
        var game = Game();
        Guid me = Guid.NewGuid(), mia = Guid.NewGuid(), leo = Guid.NewGuid();
        game.Rate(me, 8, null, Now);
        game.Rate(mia, 0, "Trop long", Now);
        game.Rate(me, 9, "Mieux à deux", Now);
        Assert.Equal(2, game.Ratings.Count);
        Assert.Equal((9, 0), (game.RatingOf(me), game.RatingOf(mia)));
        Assert.Equal(4.5m, game.Mean);

        game.Rate(leo, null, "Pas encore joué", Now);
        Assert.Equal(4.5m, game.Mean);
        Assert.False(game.LovedBy([me, mia, leo]));
        game.Rate(mia, 7, null, Now);
        game.Rate(leo, 10, null, Now);
        Assert.True(game.LovedBy([me, mia, leo]));
        Assert.Equal(8.7m, game.Mean);

        game.Rate(leo, null, null, Now);
        Assert.Equal(2, game.Ratings.Count);
        Assert.False(game.LovedBy([me, mia, leo]));
        Assert.False(game.LovedBy([]));
        Assert.Throws<ArgumentException>(() => game.Rate(me, 11, null, Now));
        Assert.Throws<ArgumentException>(() =>
            BoardGame.CreateSuggested(Household, "Cascadia", "Pour toi.", Today, Now).Rate(me, 8, null, Now));
    }

    [Fact]
    public void An_extension_belongs_to_a_base_game_of_the_same_household()
    {
        var baseGame = Game(name: "Carcassonne");
        var extension = Game(name: "Auberges et Cathédrales");
        extension.AttachTo(baseGame, Now);
        Assert.True(extension.IsExtension);
        Assert.Throws<ArgumentException>(() => Game(name: "Rivière").AttachTo(extension, Now));
        Assert.Throws<ArgumentException>(() => baseGame.AttachTo(baseGame, Now));
        Assert.Throws<ArgumentException>(() => Game().AttachTo(BoardGame.Create(Guid.NewGuid(), "Ailleurs", "home", Now), Now));
        extension.AttachTo(null, Now);
        Assert.False(extension.IsExtension);
    }

    [Fact]
    public void The_card_checks_its_ranges_and_cleans_its_categories()
    {
        var game = Game();
        game.Update("Azul", 2, 4, 30, 45, 8, 2017, "Michael Kiesling", "Plan B", ["Abstrait", " abstrait ", "Famille", ""], null, null, Now);
        Assert.Equal(["Abstrait", "Famille"], game.Categories);
        game.Update("Azul", null, null, null, null, null, null, null, null, null, "  Poser des tuiles.  ", "Règle maison", Now);
        Assert.Equal(("Poser des tuiles.", "Règle maison"), (game.Description, game.Notes));
        Assert.Throws<ArgumentException>(() => game.Update("Azul", null, null, null, null, null, null, null, null, null,
            new string('a', BoardGame.MaxDescriptionLength + 1), null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Azul", 5, 2, null, null, null, null, null, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Azul", null, null, 0, null, null, null, null, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Azul", null, null, null, null, null, 1700, null, null, null, null, null, Now));
        Assert.Throws<ArgumentException>(() => game.Update("Azul", null, null, null, null, null, null, null, null,
            Enumerable.Range(1, 11).Select(i => $"C{i}"), null, null, Now));
    }

    [Fact]
    public void BoardGameGeek_fills_only_empty_fields_and_a_new_name_forgets_the_match()
    {
        var game = Game();
        game.Update("Azul", 2, null, null, null, null, null, "Michael Kiesling", null, null, null, null, Now);
        game.ApplyBgg(new BggFacts(230802, 7.76m, 120000, 70, 2, 4, 30, 45, 8, 2017, "Autre", "Plan B Games"));
        game.MarkBggChecked(Now);
        Assert.Equal((230802, 7.8m, 120000, 70), (game.BggId, game.BggRating, game.BggVotes, game.BggRank));
        Assert.Equal((2, (int?)null), (game.MinPlayers, game.MaxPlayers)); // the players typed are kept as a pair
        Assert.Equal((30, 45, 8, 2017), (game.MinMinutes, game.MaxMinutes, game.MinAge, game.Year));
        Assert.Equal(("Michael Kiesling", "Plan B Games"), (game.Authors, game.Publisher));

        // Notes edited: the match stays; a new name forgets it.
        game.Update("Azul", 2, null, 30, 45, 8, 2017, "Michael Kiesling", "Plan B Games", null, null, "Règle maison", Now);
        Assert.Equal(230802, game.BggId);
        game.Update("Azul : Pavillon d'été", 2, null, 30, 45, 8, 2017, "Michael Kiesling", "Plan B Games", null, null, null, Now);
        Assert.Equal((null, null, (DateTimeOffset?)null), (game.BggId, game.BggRating, game.BggCheckedAt));

        game.MatchBgg(287954);
        Assert.Equal((287954, (DateTimeOffset?)null), (game.BggId, game.BggCheckedAt));
        game.ApplyBgg(BggFacts.NotFound);
        Assert.Null(game.BggId);
        Assert.Throws<ArgumentException>(() => game.MatchBgg(0));
        // An inconsistent BGG range is not kept.
        var other = Game(name: "Skyjo");
        other.ApplyBgg(new BggFacts(272739, 6.9m, 9000, null, 8, 2, null, null, null, null, null, null));
        Assert.Null(other.MinPlayers);
    }
}
