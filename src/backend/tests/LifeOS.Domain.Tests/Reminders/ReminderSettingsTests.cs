using LifeOS.Domain.Reminders;

namespace LifeOS.Domain.Tests.Reminders;

public sealed class ReminderSettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 29);

    [Fact]
    public void A_moment_is_due_once_a_day_from_its_time_and_not_much_later()
    {
        var settings = ReminderSettings.Create(Guid.NewGuid(), Guid.NewGuid(), Now);
        Assert.Empty(settings.DueMoments(Today, new TimeOnly(8, 0)));
        settings.Update(new TimeOnly(8, 0, 30), null, new TimeOnly(20, 0), new ReminderSwitches(), Now);
        Assert.Equal(new TimeOnly(8, 0), settings.MorningAt);
        Assert.Empty(settings.DueMoments(Today, new TimeOnly(7, 59)));
        Assert.Equal(["matin"], settings.DueMoments(Today, new TimeOnly(8, 10)));
        Assert.Empty(settings.DueMoments(Today, new TimeOnly(9, 0)));
        settings.MarkSent("matin", Today);
        Assert.Empty(settings.DueMoments(Today, new TimeOnly(8, 10)));
        Assert.Equal(["matin"], settings.DueMoments(Today.AddDays(1), new TimeOnly(8, 10)));
        Assert.Equal(["soir"], settings.DueMoments(Today, new TimeOnly(20, 5)));
    }

    [Fact]
    public void The_moments_stay_in_order_and_a_device_needs_https_and_its_keys()
    {
        var settings = ReminderSettings.Create(Guid.NewGuid(), Guid.NewGuid(), Now);
        Assert.Throws<ArgumentException>(() => settings.Update(new TimeOnly(12, 0), new TimeOnly(11, 0), null, new ReminderSwitches(), Now));
        Assert.Throws<ArgumentException>(() => settings.Update(null, new TimeOnly(21, 0), new TimeOnly(20, 0), new ReminderSwitches(), Now));
        Assert.Throws<ArgumentException>(() => PushDevice.Create(Guid.NewGuid(), Guid.NewGuid(), "http://push.example/x", "k", "a", Now));
        Assert.Throws<ArgumentException>(() => PushDevice.Create(Guid.NewGuid(), Guid.NewGuid(), "https://push.example/x", "", "a", Now));
        Assert.Equal("https://web.push.apple.com/x", PushDevice.Create(Guid.NewGuid(), Guid.NewGuid(), "https://web.push.apple.com/x", "k", "a", Now).Endpoint);
    }

    [Fact]
    public void A_notification_keeps_its_page_inside_the_app_and_is_read_once()
    {
        Assert.Throws<ArgumentException>(() => SentNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "task", "k", "Titre", "Texte", "https://evil.example", Now));
        Assert.Throws<ArgumentException>(() => SentNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "other", "k", "Titre", "Texte", "#/tasks", Now));
        var notification = SentNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "task", "k", " Titre ", "Texte", "", Now);
        Assert.Equal(("Titre", "#/today", (DateTimeOffset?)null), (notification.Title, notification.Url, notification.ReadAt));
        notification.MarkRead(Now);
        notification.MarkRead(Now.AddHours(1));
        Assert.Equal(Now, notification.ReadAt);
    }
}
