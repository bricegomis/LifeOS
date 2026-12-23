using LifeOS.Application.Budget.Contracts;
using LifeOS.Application.Reminders;

namespace LifeOS.Application.Tests.Reminders;

public sealed class PendingAndSportRemindersTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 7, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Pending_items_list_proposals_a_late_garmin_and_missing_statements()
    {
        var items = PendingItems.From(new PendingFacts(2, 1, 0, 3, Now.AddHours(-50), ["Courant"]), Now);
        Assert.Equal(["recipes", "exercises", "games", "garmin", "bank"], items.Select(i => i.Key));
        Assert.Equal("2 recettes suggérées", items[0].Title);
        Assert.Equal("1 proposition d'exercices", items[1].Title);
        Assert.Equal(("3 jeux de société suggérés", "#/games?tab=suggested"), (items[2].Title, items[2].Url));
        Assert.Equal("Dernière synchronisation il y a 2 jours", items[3].Detail);
        Assert.Equal("Courant", items[4].Detail);
        Assert.Equal("4 choses à traiter", PendingItems.MorningLine(items, new HashSet<string> { "proposals", "bank" }));
        Assert.Null(PendingItems.MorningLine(items, new HashSet<string>()));
    }

    [Fact]
    public void Video_games_suggested_wait_apart_from_the_board_games()
    {
        var items = PendingItems.From(new PendingFacts(0, 0, 0, 1, null, [], VideoGames: 2), Now);
        Assert.Equal(["1 jeu de société suggéré", "2 jeux vidéo suggérés"], items.Select(i => i.Title));
        Assert.Equal(("video-games", "proposals", "#/video-games?tab=suggested"), (items[1].Key, items[1].Group, items[1].Url));
    }

    [Fact]
    public void Books_suggested_wait_unless_reading_is_switched_off()
    {
        var facts = new PendingFacts(0, 0, 0, 0, null, [], Books: 1);
        var item = Assert.Single(PendingItems.From(facts, Now));
        Assert.Equal(("books", "1 livre suggéré", "#/reading?tab=suggested"), (item.Key, item.Title, item.Url));
        Assert.Empty(PendingItems.From(facts.Without(new HashSet<string> { "reading" }), Now));
    }

    [Fact]
    public void Meals_and_sessions_proposed_in_the_planner_wait_first_on_one_line()
    {
        static string Title(int meals, int sessions) =>
            Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], PlannedMeals: meals, PlannedSessions: sessions), Now)).Title;
        Assert.Equal("14 repas et 5 séances à accepter", Title(14, 5));
        Assert.Equal("1 repas à accepter", Title(1, 0));
        Assert.Equal("1 séance à accepter", Title(0, 1));

        var facts = new PendingFacts(2, 0, 0, 0, null, [], PlannedMeals: 3, PlannedSessions: 2);
        var items = PendingItems.From(facts, Now);
        Assert.Equal(["planning", "recipes"], items.Select(i => i.Key));
        Assert.Equal(("proposals", "#/planning"), (items[0].Group, items[0].Url));
        Assert.Equal("2 séances à accepter", Assert.Single(PendingItems.From(facts.Without(new HashSet<string> { "food" }), Now)).Title);
        Assert.Equal("3 repas à accepter", PendingItems.From(facts.Without(new HashSet<string> { "sport" }), Now)[0].Title);
        Assert.Equal(["recipes"], PendingItems.From(facts.Without(new HashSet<string> { "planning" }), Now).Select(i => i.Key));
    }

    [Fact]
    public void The_outlook_sync_failing_for_an_hour_goes_with_the_syncs()
    {
        Assert.Empty(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], OutlookFailingSince: Now.AddMinutes(-59)), Now));
        var item = Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], OutlookFailingSince: Now.AddMinutes(-150)), Now));
        Assert.Equal(("outlook", "garmin", "Outlook n'est plus mis à jour", "#/settings/calendar"), (item.Key, item.Group, item.Title, item.Url));
        Assert.Equal("Depuis 2 h : reconnecte ton compte Outlook.com dans Paramètres", item.Detail);
        Assert.StartsWith("Depuis 3 jours", Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], OutlookFailingSince: Now.AddDays(-3)), Now)).Detail);
    }

    [Fact]
    public void Sessions_left_to_validate_go_with_garmin()
    {
        Assert.Empty(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], 0), Now));
        var one = Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], 1), Now));
        Assert.Equal(("sessions", "garmin", "1 séance à valider", "#/today"), (one.Key, one.Group, one.Title, one.Url));
        Assert.Equal("3 séances à valider", Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], 3), Now)).Title);
        Assert.Null(PendingItems.MorningLine(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, [], 2), Now), new HashSet<string> { "proposals" }));
    }

    [Fact]
    public void Garmin_waits_24_hours_and_never_synced_says_nothing()
    {
        Assert.Empty(PendingItems.From(new PendingFacts(0, 0, 0, 0, Now.AddHours(-23), []), Now));
        Assert.Empty(PendingItems.From(new PendingFacts(0, 0, 0, 0, null, []), Now));
        Assert.Single(PendingItems.From(new PendingFacts(0, 0, 0, 0, Now.AddHours(-24), []), Now));
    }

    [Fact]
    public void Last_months_statement_is_awaited_from_the_fifth_for_accounts_still_in_use()
    {
        var accounts = new Dictionary<string, DateOnly>
        {
            ["Courant"] = new(2026, 10, 31),
            ["Livret"] = new(2026, 11, 2),
            ["Fermé"] = new(2026, 7, 31),
        };
        Assert.Empty(BudgetReadContract.MissingStatements(accounts, new DateOnly(2026, 12, 4)));
        Assert.Equal(["Courant"], BudgetReadContract.MissingStatements(accounts, new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void A_streak_is_at_stake_from_three_days_longest_first()
    {
        var message = SportReminders.StreaksAtStake([new RunningStreak("Pompes", 12, 1), new RunningStreak("Gainage", 2, 0),
            new RunningStreak("Mobilité", 30, 0)]);
        Assert.NotNull(message);
        Assert.Equal("Série en jeu", message.Title);
        Assert.Equal("Mobilité : série de 30 jours, plus de joker\nPompes : série de 12 jours, 1 joker restant", message.Body);
        Assert.Null(SportReminders.StreaksAtStake([new RunningStreak("Gainage", 2, 0)]));
    }

    [Fact]
    public void A_goal_shows_when_it_needs_a_session_each_day_left_or_is_out_of_reach()
    {
        var friday = new DateOnly(2026, 12, 11);
        var lines = SportReminders.GoalLines([new CountGoal("4 séances", 4, 2), new CountGoal("3 courses", 3, 0), new CountGoal("2 vélo", 2, 1),
            new CountGoal("5 séances", 5, 1)], friday);
        Assert.Equal(["3 courses : 3 séances en 3 jours", "5 séances : hors d'atteinte cette semaine"], lines);
        Assert.Equal(["2 vélo : encore 1 séance aujourd'hui"], SportReminders.GoalLines([new CountGoal("2 vélo", 2, 1)], new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void The_morning_counts_what_waits_and_the_evening_adds_the_goals()
    {
        var day = new ReminderDay(new Dictionary<string, int>(), [], 0, 0, true, ["3 courses : 3 séances en 3 jours"], "2 choses à traiter");
        Assert.Equal("2 choses à traiter", ReminderComposer.Compose("matin", new ReminderChoices(true, true, true, true), day)!.Body);
        Assert.Equal("3 courses : 3 séances en 3 jours", ReminderComposer.Compose("soir", new ReminderChoices(true, true, true, true), day)!.Body);
        Assert.Null(ReminderComposer.Compose("soir", new ReminderChoices(true, true, true, true, Goals: false), day));
    }
}
