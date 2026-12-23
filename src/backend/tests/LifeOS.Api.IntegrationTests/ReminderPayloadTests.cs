using System.Text.Json;
using LifeOS.Api.Reminders;
using LifeOS.Domain.Reminders;

namespace LifeOS.Api.IntegrationTests;

public class ReminderPayloadTests
{
    [Fact]
    public void A_tap_on_the_device_opens_the_message_not_the_page_it_is_about()
    {
        var sent = SentNotification.Create(Guid.NewGuid(), Guid.NewGuid(), "claude", "claude:1", "Demain : bureau", "Prépare ton sac", "#/today", DateTimeOffset.UtcNow);

        var notification = JsonDocument.Parse(ReminderPush.Payload(sent)).RootElement.GetProperty("notification");

        Assert.Equal("Prépare ton sac", notification.GetProperty("body").GetString());
        Assert.Equal($"#/notifications/{sent.Id}",
            notification.GetProperty("data").GetProperty("onActionClick").GetProperty("default").GetProperty("url").GetString());
    }
}
