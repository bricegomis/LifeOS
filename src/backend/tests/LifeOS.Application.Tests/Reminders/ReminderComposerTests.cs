using LifeOS.Application.Reminders;

namespace LifeOS.Application.Tests.Reminders;

public sealed class ReminderComposerTests
{
    private static readonly ReminderChoices All = new(true, true, true, true);

    private static ReminderDay Day(Dictionary<string, int>? supplements = null, ReminderRoutine[]? routines = null, int today = 0, int late = 0,
        bool checkin = true) => new(supplements ?? [], routines ?? [], today, late, checkin);

    [Fact]
    public void The_morning_says_the_supplements_routines_and_tasks_of_the_morning()
    {
        var message = ReminderComposer.Compose("matin", All, Day(new() { ["matin"] = 2, ["soir"] = 1 },
            [new("Mobilité", "matin"), new("Étirements", null)], today: 3, late: 1));
        Assert.Equal("Ce matin", message!.Title);
        Assert.Equal("2 prises à faire\nMobilité à faire\n3 tâches aujourd'hui, 1 en retard", message.Body);
        Assert.Equal("#/today", message.Url);
    }

    [Fact]
    public void The_evening_takes_the_routines_without_a_moment_and_sums_up_the_day()
    {
        var message = ReminderComposer.Compose("soir", All, Day(new() { ["soir"] = 1, ["choix"] = 1 }, [new("Étirements", null)], today: 1, checkin: false));
        Assert.Equal("1 prise à faire\nÉtirements à faire\nIl reste 4 choses à cocher aujourd'hui\nBilan santé du jour à faire", message!.Body);
    }

    [Fact]
    public void Nothing_left_or_a_reminder_turned_off_sends_nothing()
    {
        Assert.Null(ReminderComposer.Compose("midi", All, Day(new() { ["matin"] = 1 })));
        Assert.Null(ReminderComposer.Compose("matin", All with { Supplements = false, Tasks = false }, Day(new() { ["matin"] = 1 }, today: 2)));
        Assert.Null(ReminderComposer.Compose("soir", new(false, false, false, false), Day(new() { ["soir"] = 1 }, checkin: false)));
        Assert.Throws<ArgumentException>(() => ReminderComposer.Compose("nuit", All, Day()));
    }
}
