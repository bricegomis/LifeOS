using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Games;
using LifeOS.Api.Planning;
using LifeOS.Api.Reminders;
using LifeOS.Api.Sports;
using LifeOS.Api.Tasks;
using LifeOS.Api.VideoGames;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Reminders;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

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
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/reminders/devices?endpoint={Uri.EscapeDataString(Device("phone").Endpoint)}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await mine.DeleteAsync($"/api/reminders/devices?endpoint={Uri.EscapeDataString(Device("phone").Endpoint)}")).StatusCode);
        Assert.Equal(0, (await Read<ReminderSettingsDto>(await mine.GetAsync("/api/reminders/settings"))).Devices);
        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PostAsync("/api/reminders/test", null)).StatusCode);
    }

    private static (DateOnly Day, TimeOnly Time) ParisNow()
    {
        var local = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris"));
        return (DateOnly.FromDateTime(local.DateTime), new TimeOnly(local.Hour, local.Minute));
    }

    [Fact]
    public async Task A_todo_at_its_time_lands_once_in_the_bell_of_its_account()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var sender = factory.Services.GetServices<IHostedService>().OfType<ReminderSender>().Single();
        var (day, time) = ParisNow();

        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Sans échéance", null, null, null, null, null, DueAt: new TimeOnly(9, 0), RemindMinutesBefore: 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await mine.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Mauvais délai", null, day, null, null, null, DueAt: time, RemindMinutesBefore: 30))).StatusCode);
        var todo = await Read<TodoDto>(await mine.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Appeler la banque", null, day, 15, null, null, DueAt: time, RemindMinutesBefore: 0)));
        Assert.Equal((time, (int?)0), (todo.DueAt, todo.RemindMinutesBefore));
        await Read<TodoDto>(await mine.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Sans rappel", null, day, null, null, null, DueAt: time, RemindMinutesBefore: null)));

        // Without settings nothing is sent; with them, once, even without a device or VAPID keys.
        await sender.RunOnceAsync(CancellationToken.None);
        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null)));
        await sender.RunOnceAsync(CancellationToken.None);
        await sender.RunOnceAsync(CancellationToken.None);
        var bell = await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"));
        var sent = Assert.Single(bell.Items);
        Assert.Equal((1, "task", "Appeler la banque", $"#/tasks/todo/{todo.Id}", false), (bell.Unread, sent.Kind, sent.Title, sent.Url, sent.Read));

        // Another account of another household sees nothing and cannot read it.
        Assert.Empty((await Read<NotificationsDto>(await other.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/reminders/notifications/{sent.Id}/read", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsync($"/api/reminders/notifications/{sent.Id}/read", null)).StatusCode);
        Assert.Equal(0, (await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Unread);
        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsync("/api/reminders/notifications/read", null)).StatusCode);

        // Deleted, it leaves the bell, is not sent again while the task is still due, and « Annuler » brings it back.
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/reminders/notifications/{sent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mine.DeleteAsync($"/api/reminders/notifications/{sent.Id}")).StatusCode);
        await sender.RunOnceAsync(CancellationToken.None);
        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/reminders/notifications/{sent.Id}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsync($"/api/reminders/notifications/{sent.Id}/restore", null)).StatusCode);
        Assert.Equal(sent.Id, Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items).Id);
    }

    [Fact]
    public async Task An_account_with_a_device_but_no_saved_settings_gets_the_default_settings()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        var sender = factory.Services.GetServices<IHostedService>().OfType<ReminderSender>().Single();
        var (day, time) = ParisNow();
        var todo = await Read<TodoDto>(await mine.PostAsJsonAsync("/api/tasks/todos",
            new TodoRequest(null, "Appeler le garage", null, day, null, null, null, DueAt: time, RemindMinutesBefore: 0)));

        // The device was subscribed but the settings page never saved: the defaults it shows apply.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
            var household = await db.Todos.Where(t => t.Id == todo.Id).Select(t => t.HouseholdId).SingleAsync();
            var user = await db.HouseholdMembers.Where(m => m.HouseholdId == household).Select(m => m.UserId).SingleAsync();
            db.PushDevices.Add(PushDevice.Create(household, user, Device("phone").Endpoint, Device("phone").Keys.P256dh,
                Device("phone").Keys.Auth, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }
        await sender.RunOnceAsync(CancellationToken.None);
        var sent = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal(("task", "Appeler le garage"), (sent.Kind, sent.Title));
        var settings = await Read<ReminderSettingsDto>(await mine.GetAsync("/api/reminders/settings"));
        Assert.Equal((new TimeOnly(20, 0), true, 1), (settings.StreakAt!.Value, settings.TimedTasks, settings.Devices));
    }

    [Fact]
    public async Task Timed_tasks_can_be_switched_off_and_a_routine_keeps_its_time()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        var sender = factory.Services.GetServices<IHostedService>().OfType<ReminderSender>().Single();
        var (day, time) = ParisNow();

        var routine = await Read<TaskRoutineDetailDto>(await mine.PostAsJsonAsync("/api/tasks/routines",
            new TaskRoutineRequest(null, "Sortir les poubelles", null, null, null, null, new RecurrenceRequest("delay", null, null, null, null, 1),
                day, At: time, RemindMinutesBefore: 0)));
        Assert.Equal((time, (int?)0), (routine.Routine.At, routine.Routine.RemindMinutesBefore));

        var off = await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings",
            new ReminderSettingsRequest(null, null, null, TimedTasks: false)));
        Assert.False(off.TimedTasks);
        await sender.RunOnceAsync(CancellationToken.None);
        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);

        await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null)));
        await sender.RunOnceAsync(CancellationToken.None);
        var sent = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal($"#/tasks/routine/{routine.Routine.Id}", sent.Url);
    }

    [Fact]
    public async Task A_planned_session_reminds_at_its_time_and_waits_to_be_validated_once_its_day_passed()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());
        var sender = factory.Services.GetServices<IHostedService>().OfType<ReminderSender>().Single();
        var (day, time) = ParisNow();

        // Yesterday's session with nothing to validate it waits in « À traiter » until it is decided.
        var missed = await Read<PlannedSessionDto>(await mine.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(day.AddDays(-1), new TimeOnly(18, 0), 45, "running")));
        Assert.Equal("tovalidate", missed.State);
        var pending = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending);
        Assert.Equal(("sessions", "garmin", "1 séance à valider", "#/today"), (pending.Key, pending.Group, pending.Title, pending.Url));
        Assert.Empty((await Read<NotificationsDto>(await stranger.GetAsync("/api/reminders/notifications"))).Pending);
        await Read<PlannedSessionDto>(await mine.PostAsJsonAsync($"/api/planning/sessions/{missed.Id}/not-done", new SessionNotDoneRequest("Malade")));
        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending);

        // Today's session at the next quarter hour with « Me prévenir » 15 min before lands in the bell once (planner hours only).
        var start = new TimeOnly(time.Hour, time.Minute / 15 * 15).AddMinutes(time.Minute % 15 == 0 ? 0 : 15);
        if (start < new TimeOnly(6, 0) || start > new TimeOnly(20, 45) || start < time) return;
        await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null)));
        await Read<PlannedSessionDto>(await mine.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(day, start, 15, "crossfit", Note: null, RemindMinutesBefore: 15)));
        await Read<PlannedSessionDto>(await mine.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(day, start, 15, "running")));
        await sender.RunOnceAsync(CancellationToken.None);
        await sender.RunOnceAsync(CancellationToken.None);
        var sent = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal(("task", "Crossfit", "#/planning"), (sent.Kind, sent.Title, sent.Url));
    }

    [Fact]
    public async Task A_sport_routine_behind_is_nudged_once_at_a_time_its_account_chose()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var sender = factory.Services.GetServices<IHostedService>().OfType<ReminderSender>().Single();
        var time = ParisNow().Time;

        var squat = await Read<ExerciseDto>(await mine.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Squat profond", null, "hold", null)));
        var routine = (await Read<RoutineReportDto>(await mine.PostAsJsonAsync("/api/sport/routines",
            new RoutineRequest(null, "Squat profond", null, 0, [new RoutineLineRequest(squat.Id, 6, 60, null)])))).Routine.Id;
        var started = await Read<RoutineReportDto>(await mine.PostAsJsonAsync($"/api/sport/routines/{routine}/sessions", new RoutineSessionStartRequest(null)));
        var sets = $"/api/sport/routines/{routine}/sessions/{started.TodaySessions[0].Id}/exercises/{squat.Id}";
        await Read<RoutineReportDto>(await mine.PutAsJsonAsync(sets, new ExerciseSetsRequest(2)));

        // Off, then on at the current time: half of the sets are expected at the only time of the day.
        var off = await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null, RoutineNudgesAt: [])));
        Assert.Empty(off.RoutineNudgesAt);
        await sender.RunOnceAsync(CancellationToken.None);
        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        var on = await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null, RoutineNudgesAt: [time])));
        Assert.Equal([time], on.RoutineNudgesAt);
        await sender.RunOnceAsync(CancellationToken.None);
        await sender.RunOnceAsync(CancellationToken.None);
        var sent = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Items);
        Assert.Equal(("routine", "Routines à avancer", "Squat profond : 2 sur 6 séries"), (sent.Kind, sent.Title, sent.Body));

        // Another account keeps its own times and hears nothing of it.
        Assert.Equal(3, (await Read<ReminderSettingsDto>(await other.GetAsync("/api/reminders/settings"))).RoutineNudgesAt.Count);
        Assert.Empty((await Read<NotificationsDto>(await other.GetAsync("/api/reminders/notifications"))).Items);
    }

    [Fact]
    public async Task Claudes_suggestions_wait_at_the_top_of_the_bell_of_the_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());

        Assert.Empty((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending);
        await Read<BoardGameDto>(await mine.PostAsJsonAsync("/api/games/board-games",
            new BoardGameCreateRequest("Azul", "suggested", SuggestionReason: "Court et joli")));
        var pending = Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending);
        Assert.Equal(("games", "proposals", "1 jeu de société suggéré", "#/games?tab=suggested"), (pending.Key, pending.Group, pending.Title, pending.Url));
        // Video games wait on their own line, and leave the bell once seen without touching the board games (ADR 0042).
        await Read<VideoGameDto>(await mine.PostAsJsonAsync("/api/video-games/games", new VideoGameCreateRequest("Hades", "suggested", SuggestionReason: "Parties courtes")));
        var both = (await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending;
        Assert.Equal(["1 jeu de société suggéré", "1 jeu vidéo suggéré"], both.Select(p => p.Title));
        Assert.Equal(HttpStatusCode.NoContent, (await mine.PostAsync("/api/reminders/pending-items/video-games/read", null)).StatusCode);
        Assert.Equal("games", Assert.Single((await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"))).Pending).Key);
        Assert.Empty((await Read<NotificationsDto>(await stranger.GetAsync("/api/reminders/notifications"))).Pending);

        var settings = await Read<ReminderSettingsDto>(await mine.PutAsJsonAsync("/api/reminders/settings",
            new ReminderSettingsRequest(null, null, null, StreakAt: new TimeOnly(19, 30), PendingProposals: false)));
        Assert.Equal((new TimeOnly(19, 30), false, true), (settings.StreakAt, settings.PendingProposals, settings.Goals));
    }

    [Fact]
    public async Task Meals_and_sessions_proposed_in_the_planner_wait_until_decided_even_once_seen()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var mine = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await mine.ConnectMcpAsync();
        var day = ParisNow().Item1.AddDays(1);
        async Task<IReadOnlyList<PendingItemDto>> Pending(HttpClient client) =>
            (await Read<NotificationsDto>(await client.GetAsync("/api/reminders/notifications"))).Pending;

        var called = await mcp.CallToolAsync("propose_sport_sessions", new Dictionary<string, object?>
        {
            ["explanation"] = "Une sortie, le repas après.",
            ["sessions"] = new object[] { new { date = day.ToString("yyyy-MM-dd"), start = "07:00", sport = "running" } },
            ["meals"] = new object[]
            {
                new { date = day.ToString("yyyy-MM-dd"), moment = "lunch", elements = new[] { new { kind = "text", text = "Bowl" } } },
                new { date = day.ToString("yyyy-MM-dd"), moment = "dinner", elements = new[] { new { kind = "text", text = "Soupe" } } },
            },
        });
        Assert.NotEqual(true, called.IsError);

        var item = Assert.Single(await Pending(mine));
        Assert.Equal(("planning", "proposals", "2 repas et 1 séance à accepter", "#/planning"), (item.Key, item.Group, item.Title, item.Url));
        Assert.Empty(await Pending(stranger));

        // « Tout marquer comme lu » does not answer a proposal.
        (await mine.PostAsync("/api/reminders/notifications/read", null)).EnsureSuccessStatusCode();
        Assert.Equal("planning", Assert.Single(await Pending(mine)).Key);

        var proposal = Assert.Single((await mine.GetFromJsonAsync<List<MealProposalDto>>("/api/planning/proposals"))!);
        (await mine.PostAsJsonAsync($"/api/planning/proposals/{proposal.Id}/accept", new ProposalDecisionRequest(null))).EnsureSuccessStatusCode();
        Assert.Empty(await Pending(mine));
    }

    [Fact]
    public async Task Claude_sends_five_messages_a_day_to_the_bell_unless_switched_off()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        var (user, otherUser) = (Guid.NewGuid(), Guid.NewGuid());
        using var mine = factory.CreateClient().AsUser(user);
        using var other = factory.CreateClient().AsUser(otherUser);
        await using var mcp = await factory.CreateClient().AsUser(user).ConnectMcpAsync();

        var first = await mcp.CallToolAsync("send_notification", Args(new() { ["title"] = "Demain : bureau", ["text"] = "Prépare ton sac", ["page"] = "/sports" }));
        Assert.True(first.IsError != true, Text(first));
        var bell = await Read<NotificationsDto>(await mine.GetAsync("/api/reminders/notifications"));
        var sent = Assert.Single(bell.Items);
        Assert.Equal(("claude", "Demain : bureau", "#/sports", 1), (sent.Kind, sent.Title, sent.Url, bell.Unread));
        Assert.Empty((await Read<NotificationsDto>(await other.GetAsync("/api/reminders/notifications"))).Items);

        for (var i = 0; i < 4; i++)
            Assert.True((await mcp.CallToolAsync("send_notification", Args(new() { ["title"] = $"Message {i}", ["text"] = "Texte" }))).IsError != true);
        // A deleted message still counts among the five of the day.
        Assert.Equal(HttpStatusCode.NoContent, (await mine.DeleteAsync($"/api/reminders/notifications/{sent.Id}")).StatusCode);
        var sixth = await mcp.CallToolAsync("send_notification", Args(new() { ["title"] = "Encore", ["text"] = "Texte" }));
        Assert.True(sixth.IsError);
        Assert.Contains("5 messages", Text(sixth));

        await Read<ReminderSettingsDto>(await other.PutAsJsonAsync("/api/reminders/settings", new ReminderSettingsRequest(null, null, null, ClaudeMessages: false)));
        await using var otherMcp = await factory.CreateClient().AsUser(otherUser).ConnectMcpAsync();
        var off = await otherMcp.CallToolAsync("send_notification", Args(new() { ["title"] = "Demain", ["text"] = "Texte" }));
        Assert.True(off.IsError);
        Assert.Contains("coupés", Text(off));
    }

    private static Dictionary<string, object?> Args(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));

    private static string Text(CallToolResult result) =>
        string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
