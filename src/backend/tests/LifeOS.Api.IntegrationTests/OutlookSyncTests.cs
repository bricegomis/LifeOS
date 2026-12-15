using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Planning;
using LifeOS.Api.Reminders;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Planning;
using LifeOS.Domain.Planning;
using LifeOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0038: the planner written to an Outlook.com calendar, against a fake Microsoft.</summary>
[Collection(PostgresCollection.Name)]
public sealed class OutlookSyncTests(PostgresContainerFixture postgres)
{
    private const string Connection = "/api/planning/outlook-connection";
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);

    /// <summary>Microsoft's sign-in and an Outlook.com account with its calendars, in memory.</summary>
    private sealed class FakeOutlook : IOutlookCalendar
    {
        private int _ids;
        public bool Approve { get; set; }
        public bool RefuseToken { get; set; }
        public Dictionary<string, string> Calendars { get; } = new() { ["CAL-OLD"] = "LifeOS" };
        public Dictionary<string, (string Calendar, OutlookEventContent Content)> Events { get; } = [];
        public List<string> RefreshTokensUsed { get; } = [];
        public int Writes { get; private set; }

        public bool Enabled => true;

        public Task<OutlookDeviceCode> StartSignInAsync(CancellationToken ct) =>
            Task.FromResult(new OutlookDeviceCode("DC", "K7QM-4TZP", "https://www.microsoft.com/link", 900, 5));

        public Task<OutlookSignInResult> PollSignInAsync(string deviceCode, CancellationToken ct) => Task.FromResult(Approve
            ? new OutlookSignInResult(OutlookSignInResult.Approved, Tokens("RT-0"))
            : new OutlookSignInResult(OutlookSignInResult.Waiting));

        public Task<OutlookTokens> RenewAsync(string refreshToken, CancellationToken ct)
        {
            RefreshTokensUsed.Add(refreshToken);
            if (RefuseToken) throw new OutlookAuthorizationException("invalid_grant");
            return Task.FromResult(Tokens($"RT-{RefreshTokensUsed.Count}"));
        }

        public Task<string?> CreateCalendarAsync(string accessToken, string name, CancellationToken ct)
        {
            if (Calendars.ContainsValue(name)) return Task.FromResult<string?>(null);
            var id = $"CAL-{++_ids}";
            Calendars[id] = name;
            return Task.FromResult<string?>(id);
        }

        public Task<string> CreateEventAsync(string accessToken, string calendarId, OutlookEventContent content, CancellationToken ct)
        {
            if (!Calendars.ContainsKey(calendarId)) throw new OutlookCalendarMissingException();
            Writes++;
            var id = $"EV-{++_ids}";
            Events[id] = (calendarId, content);
            return Task.FromResult(id);
        }

        public Task<bool> UpdateEventAsync(string accessToken, string eventId, OutlookEventContent content, CancellationToken ct)
        {
            Writes++;
            if (!Events.TryGetValue(eventId, out var e)) return Task.FromResult(false);
            Events[eventId] = (e.Calendar, content);
            return Task.FromResult(true);
        }

        public Task DeleteEventAsync(string accessToken, string eventId, CancellationToken ct)
        {
            Writes++;
            Events.Remove(eventId);
            return Task.CompletedTask;
        }

        public void DeleteCalendar(string id)
        {
            Calendars.Remove(id);
            foreach (var e in Events.Where(e => e.Value.Calendar == id).ToList()) Events.Remove(e.Key);
        }

        private static OutlookTokens Tokens(string refresh) => new("AT", DateTimeOffset.UtcNow.AddHours(1), refresh, "moi@outlook.com");
    }

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>A database context of its own scope, disposed with it.</summary>
    private sealed class ScopedDb(IServiceScope scope) : IAsyncDisposable
    {
        public LifeOSDbContext Context { get; } = scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
        public ValueTask DisposeAsync() { scope.Dispose(); return ValueTask.CompletedTask; }
    }

    private static ScopedDb Db(IServiceProvider services) => new(services.CreateScope());

    private static async Task Sync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var scopes = scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>();
        await scope.ServiceProvider.GetRequiredService<OutlookSyncLibrary>().SyncAllAsync(scopes, CancellationToken.None);
    }

    private static IReadOnlyList<OutlookEventContent> InCalendar(FakeOutlook outlook, string calendar) =>
        outlook.Events.Values.Where(e => e.Calendar == calendar).Select(e => e.Content).OrderBy(e => e.Start).ToList();

    [Fact]
    public async Task The_shipped_settings_name_the_Microsoft_application()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal("off", (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).Status);
    }

    [Fact]
    public async Task Without_a_Microsoft_application_the_sync_says_so_and_cannot_start()
    {
        await using var root = new LifeOSApiFactory(postgres.ConnectionString);
        await using var factory = root.WithWebHostBuilder(b => b.UseSetting("Outlook:ClientId", ""));
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal("unconfigured", (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"{Connection}/sign-in", null)).StatusCode);
    }

    [Fact]
    public async Task The_plan_is_written_to_a_LifeOS_calendar_and_kept_in_step_until_disconnected()
    {
        var outlook = new FakeOutlook();
        await using var root = new LifeOSApiFactory(postgres.ConnectionString);
        await using var factory = root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOutlookCalendar>();
            services.AddSingleton<IOutlookCalendar>(outlook);
        }));
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());

        var meal = await Read<PlannedMealDto>(await http.PostAsJsonAsync("/api/planning/meals", new PlannedMealRequest(Day, "dinner",
            Elements: [new MealElementInput("text", Text: "Soupe")])));
        var run = await Read<PlannedSessionDto>(await http.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(Day, new TimeOnly(7, 0), 45, "running", DistanceKm: 8)));

        // Sign-in with a device code: waiting, then approved.
        Assert.Equal("off", (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).Status);
        var code = await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in", null));
        Assert.Equal(("code", "K7QM-4TZP", "https://www.microsoft.com/link", 5), (code.Status, code.UserCode, code.VerificationUri, code.PollSeconds));
        Assert.Equal("code", (await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in/poll", null))).Status);
        outlook.Approve = true;
        var on = await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in/poll", null));
        Assert.Equal(("on", "moi@outlook.com", (string?)null, 2), (on.Status, on.Account, on.CalendarName, on.PendingChanges));
        Assert.Null(on.UserCode);

        // The first pass creates the calendar beside the account's own « LifeOS » and writes the plan, without reminder.
        await Sync(factory.Services);
        var synced = await Read<OutlookConnectionDto>(await http.GetAsync(Connection));
        Assert.Equal(("LifeOS (2)", 0, false), (synced.CalendarName, synced.PendingChanges, synced.NeedsReconnect));
        Assert.NotNull(synced.LastSentAt);
        var calendar = outlook.Calendars.Single(c => c.Value == "LifeOS (2)").Key;
        var written = InCalendar(outlook, calendar);
        Assert.Equal(["Course 45 min · 8 km", "Dîner — Soupe"], written.Select(e => e.Subject));
        Assert.Equal(meal.Start, TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(written[1].Start, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime));
        Assert.Contains("Lieu : Maison", written[1].Body);

        // Nothing changed: nothing sent.
        var writes = outlook.Writes;
        await Sync(factory.Services);
        Assert.Equal(writes, outlook.Writes);

        // A session changed in LifeOS is replaced; a meal deleted by hand in Outlook is written again at its next change.
        await Read<PlannedSessionDto>(await http.PutAsJsonAsync($"/api/planning/sessions/{run.Id}",
            new PlannedSessionRequest(Day, new TimeOnly(7, 0), 30, "running", DistanceKm: 8)));
        outlook.Events.Remove(outlook.Events.Single(e => e.Value.Content.Subject.StartsWith("Dîner")).Key);
        await Read<PlannedMealDto>(await http.PutAsJsonAsync($"/api/planning/meals/{meal.Id}", new PlannedMealRequest(Day, "dinner",
            Note: "Avec les voisins", Elements: [new MealElementInput("text", Text: "Soupe")])));
        Assert.Equal(2, (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).PendingChanges);
        await Sync(factory.Services);
        written = InCalendar(outlook, calendar);
        Assert.Equal(["Course 30 min · 8 km", "Dîner — Soupe"], written.Select(e => e.Subject));
        Assert.Contains("Avec les voisins", written[1].Body);

        // A session deleted in LifeOS is deleted in Outlook; an event older than the window is forgotten, left in Outlook.
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"/api/planning/sessions/{run.Id}")).StatusCode);
        Guid household;
        await using (var scoped = Db(factory.Services))
        {
            var db = scoped.Context;
            household = (await db.OutlookConnections.SingleAsync(c => c.CalendarId == calendar)).HouseholdId;
            outlook.Events["EV-ANCIENT"] = (calendar, written[0] with { Subject = "Vieux dîner" });
            db.OutlookEvents.Add(OutlookEvent.Create(household, "meal-ancient@lifeos", "EV-ANCIENT", DateTimeOffset.UtcNow.AddDays(-60), "x"));
            await db.SaveChangesAsync();
        }
        await Sync(factory.Services);
        Assert.Equal(["Vieux dîner", "Dîner — Soupe"], InCalendar(outlook, calendar).Select(e => e.Subject));
        await using (var scoped = Db(factory.Services))
            Assert.Equal(["meal-" + meal.Id + "@lifeos"], await scoped.Context.OutlookEvents.Where(e => e.HouseholdId == household).Select(e => e.Key).ToListAsync());

        // The calendar deleted by hand is created again, with everything in it.
        outlook.DeleteCalendar(calendar);
        await Read<PlannedMealDto>(await http.PutAsJsonAsync($"/api/planning/meals/{meal.Id}", new PlannedMealRequest(Day, "dinner",
            Note: "Chez nous", Elements: [new MealElementInput("text", Text: "Soupe")])));
        await Sync(factory.Services);
        await Sync(factory.Services);
        var again = outlook.Calendars.Single(c => c.Value == "LifeOS (2)").Key;
        Assert.NotEqual(calendar, again);
        Assert.Equal(["Dîner — Soupe"], InCalendar(outlook, again).Select(e => e.Subject));

        // Microsoft refuses the token: nothing is sent, the connection asks to reconnect; after an hour, « À traiter » says so.
        factory.Services.GetRequiredService<OutlookTokenCache>().Forget(household);
        outlook.RefuseToken = true;
        await Read<PlannedMealDto>(await http.PutAsJsonAsync($"/api/planning/meals/{meal.Id}", new PlannedMealRequest(Day, "dinner",
            Note: "Au jardin", Elements: [new MealElementInput("text", Text: "Soupe")])));
        await Sync(factory.Services);
        var refused = await Read<OutlookConnectionDto>(await http.GetAsync(Connection));
        Assert.True(refused.NeedsReconnect);
        Assert.NotNull(refused.FailingSince);
        Assert.Equal(1, refused.PendingChanges);
        Assert.DoesNotContain((await Read<NotificationsDto>(await http.GetAsync("/api/reminders/notifications"))).Pending, p => p.Key == "outlook");
        await using (var scoped = Db(factory.Services))
            await scoped.Context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE planning.outlook_connections SET \"FailingSince\" = now() - interval '2 hours' WHERE \"HouseholdId\" = {household}");
        var bell = await Read<NotificationsDto>(await http.GetAsync("/api/reminders/notifications"));
        Assert.Equal("Outlook n'est plus mis à jour", Assert.Single(bell.Pending, p => p.Key == "outlook").Title);
        Assert.DoesNotContain((await Read<NotificationsDto>(await other.GetAsync("/api/reminders/notifications"))).Pending, p => p.Key == "outlook");

        // Signing in again keeps the calendar; the refresh token Microsoft gives back is the one used next time.
        outlook.RefuseToken = false;
        Assert.Equal("code", (await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in", null))).Status);
        var back = await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in/poll", null));
        Assert.Equal(("on", false, "LifeOS (2)"), (back.Status, back.NeedsReconnect, back.CalendarName));
        factory.Services.GetRequiredService<OutlookTokenCache>().Forget(household);
        await Sync(factory.Services);
        Assert.Equal("RT-0", outlook.RefreshTokensUsed[^1]);
        Assert.Contains("Au jardin", InCalendar(outlook, again).Single().Body);
        Assert.DoesNotContain((await Read<NotificationsDto>(await http.GetAsync("/api/reminders/notifications"))).Pending, p => p.Key == "outlook");

        // Another household sees and changes nothing of it.
        Assert.Equal("off", (await Read<OutlookConnectionDto>(await other.GetAsync(Connection))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(Connection)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Connection}/sign-in")).StatusCode);

        // Disconnecting forgets the token and what was written; the calendar stays in Outlook as it is.
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync(Connection)).StatusCode);
        Assert.Equal("off", (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).Status);
        await using (var scoped = Db(factory.Services))
            Assert.False(await scoped.Context.OutlookEvents.AnyAsync(e => e.HouseholdId == household));
        Assert.Single(InCalendar(outlook, again));
    }

    [Fact]
    public async Task A_sign_in_can_be_abandoned_and_leaves_nothing()
    {
        var outlook = new FakeOutlook();
        await using var root = new LifeOSApiFactory(postgres.ConnectionString);
        await using var factory = root.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOutlookCalendar>();
            services.AddSingleton<IOutlookCalendar>(outlook);
        }));
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal("code", (await Read<OutlookConnectionDto>(await http.PostAsync($"{Connection}/sign-in", null))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Connection}/sign-in")).StatusCode);
        Assert.Equal("off", (await Read<OutlookConnectionDto>(await http.GetAsync(Connection))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync(Connection)).StatusCode);
    }
}
