using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Reminders;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0024: reminder settings and push devices, private to their account.</summary>
[Collection(PostgresCollection.Name)]
public sealed class RemindersTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static PushDeviceRequest Device(string id) =>
        new($"https://web.push.apple.com/{id}", new PushDeviceKeys("BNcRdreALRFXTkOOUHK1EtK2wtaz5Ry4YfYCA_0QTpQtUbVlUls0VJXg7A8u-Ts1XbjhazAkj7I99e8QcYP7DkM", "tBHItJI5svbpez7KI4CCXg"));

    [Fact]
    public async Task Without_keys_notifications_are_unavailable()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var settings = await Read<ReminderSettingsDto>(await client.GetAsync("/api/reminders/settings"));
        Assert.False(settings.Available);
        Assert.Null(settings.PublicKey);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/reminders/devices", Device("a"))).StatusCode);
    }

    [Fact]
    public async Task Settings_and_devices_belong_to_their_account()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString, webPush: true);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());

        var empty = await Read<ReminderSettingsDto>(await mine.GetAsync("/api/reminders/settings"));
        Assert.True(empty.Available);
        Assert.Equal("BTestPublicKey", empty.PublicKey);
        Assert.Equal((null, null, null, 0), (empty.MorningAt, empty.NoonAt, empty.EveningAt, empty.Devices));

        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PutAsJsonAsync("/api/reminders/settings",
            new ReminderSettingsRequest(new TimeOnly(12, 0), new TimeOnly(8, 0), null))).StatusCode);
        var saved = await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings",
            new ReminderSettingsRequest(new TimeOnly(7, 30), null, new TimeOnly(21, 0), Tasks: false)));
        Assert.Equal((new TimeOnly(7, 30), (TimeOnly?)null, new TimeOnly(21, 0), false, true), (saved.MorningAt, saved.NoonAt, saved.EveningAt, saved.Tasks, saved.Supplements));

        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PostAsJsonAsync("/api/reminders/devices",
            new PushDeviceRequest("http://insecure.example/x", Device("x").Keys))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsJsonAsync("/api/reminders/devices", Device("phone"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsJsonAsync("/api/reminders/devices", Device("phone"))).StatusCode);
        Assert.Equal(1, (await Read<ReminderSettingsDto>(await mine.GetAsync("/api/reminders/settings"))).Devices);

        // Another account sees neither the settings nor the device, and cannot remove it.
        var theirs = await Read<ReminderSettingsDto>(await other.GetAsync("/api/reminders/settings"));
        Assert.Equal((null, 0), (theirs.MorningAt, theirs.Devices));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/api/reminders/devices/remove",
            new PushDeviceRemoveRequest(Device("phone").Endpoint))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsJsonAsync("/api/reminders/devices/remove",
            new PushDeviceRemoveRequest(Device("phone").Endpoint))).StatusCode);
        Assert.Equal(0, (await Read<ReminderSettingsDto>(await mine.GetAsync("/api/reminders/settings"))).Devices);
        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PostAsync("/api/reminders/test", null)).StatusCode);
    }
}
