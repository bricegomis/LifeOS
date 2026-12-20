using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0039: the status of each day (office, remote, travel, off) per profile, read by the planner and by Claude.</summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkdayTests(PostgresContainerFixture postgres)
{
    private const string Workdays = "/api/planning/workdays";
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static Task<List<WorkdayDto>> List(HttpClient client, DateOnly from, DateOnly to, Guid? profile = null) =>
        client.GetFromJsonAsync<List<WorkdayDto>>($"{Workdays}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}" + (profile is { } p ? $"&profileId={p}" : ""))!;

    [Fact]
    public async Task A_day_gets_one_status_per_profile_that_can_be_replaced_and_removed()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());

        // The main profile by default; setting the same day again replaces the status.
        var remote = await Read<WorkdayDto>(await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "remote")));
        Assert.Equal(("remote", "Télétravail", true, (string?)null), (remote.Status, remote.StatusLabel, remote.Main, remote.Note));
        var off = await Read<WorkdayDto>(await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "off", "Noël")));
        Assert.Equal((remote.Id, "off", "Noël"), (off.Id, off.Status, off.Note));

        // Another profile has its own status the same day.
        var child = (await Read<JsonElement>(await http.PostAsJsonAsync("/api/households/profiles/", new { displayName = "Léo", portionCoefficient = 0.5m })))
            .GetProperty("id").GetGuid();
        var childDay = await Read<WorkdayDto>(await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "travel", ProfileId: child)));
        Assert.Equal(("Léo", false), (childDay.ProfileName, childDay.Main));
        Assert.Equal(2, (await List(http, Day, Day)).Count);
        Assert.Single(await List(http, Day, Day, child));

        // Unknown statuses, long notes and too long ranges are refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "holiday"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "office", new string('x', 201)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync($"{Workdays}?from={Day:yyyy-MM-dd}&to={Day.AddDays(70):yyyy-MM-dd}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Workdays}/{off.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.DeleteAsync($"{Workdays}/{off.Id}")).StatusCode);
        Assert.Equal(child, Assert.Single(await List(http, Day, Day)).ProfileId);
    }

    [Fact]
    public async Task Meals_and_sessions_carry_the_status_of_their_day_and_nothing_is_removed()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var commute = await Read<PlannedSessionDto>(await http.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(Day, new TimeOnly(7, 30), 30, "cycling", DistanceKm: 10, Note: "Vélo taf (aller)")));
        await Read<PlannedSessionDto>(await http.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(Day.AddDays(1), new TimeOnly(7, 30), 30, "cycling", Note: "Vélo taf (aller)")));
        await Read<PlannedMealDto>(await http.PostAsJsonAsync("/api/planning/meals", new PlannedMealRequest(Day, "lunch", Place: "work",
            Elements: [new MealElementInput("text", Text: "Taboulé")])));
        Assert.Null(Assert.Single(await Sessions(http, Day, Day)).Workday);

        await Read<WorkdayDto>(await http.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "remote")));
        var sessions = await Sessions(http, Day, Day.AddDays(1));
        Assert.Equal(["remote", null], sessions.Select(s => s.Workday));
        Assert.Equal(("planned", commute.Id), (sessions[0].State, sessions[0].Id));
        var meal = Assert.Single((await http.GetFromJsonAsync<List<PlannedMealDto>>($"/api/planning/meals?from={Day:yyyy-MM-dd}&to={Day:yyyy-MM-dd}"))!);
        Assert.Equal(("remote", "work"), (meal.Workday, meal.Place));
    }

    [Fact]
    public async Task Claude_reads_sets_and_clears_workdays()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();

        var set = await Call(mcp, "set_workday", new() { ["date"] = Day.ToString("yyyy-MM-dd"), ["status"] = "remote", ["note"] = "livraison" });
        Assert.Equal("remote", set.GetProperty("status").GetString());
        await Read<PlannedSessionDto>(await http.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(Day, new TimeOnly(17, 0), 30, "cycling", Note: "Vélo taf (retour)")));
        var read = await Call(mcp, "get_workdays", new() { ["from"] = Day.ToString("yyyy-MM-dd"), ["to"] = Day.AddDays(6).ToString("yyyy-MM-dd") });
        Assert.Equal(("remote", "livraison", true), (read[0].GetProperty("status").GetString(), read[0].GetProperty("note").GetString(),
            read[0].GetProperty("main").GetBoolean()));
        var planned = await Call(mcp, "get_planned_sessions", new() { ["from"] = Day.ToString("yyyy-MM-dd"), ["to"] = Day.ToString("yyyy-MM-dd") });
        Assert.Equal("remote", planned[0].GetProperty("workday").GetString());
        Assert.Contains("office, remote", await Error(mcp, "set_workday", new() { ["date"] = Day.ToString("yyyy-MM-dd"), ["status"] = "nope" }));

        await Call(mcp, "clear_workday", new() { ["date"] = Day.ToString("yyyy-MM-dd") });
        Assert.Empty(await List(http, Day, Day));
    }

    [Fact]
    public async Task Workdays_stay_in_their_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var a = factory.CreateClient().AsUser(Guid.NewGuid());
        using var b = factory.CreateClient().AsUser(Guid.NewGuid());
        var day = await Read<WorkdayDto>(await a.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "remote")));

        Assert.Empty(await List(b, Day, Day));
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{Workdays}/{day.Id}")).StatusCode);
        // B cannot write a status for A's profile.
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PutAsJsonAsync(Workdays, new WorkdayRequest(Day, "office", ProfileId: day.ProfileId))).StatusCode);
        Assert.Equal("remote", Assert.Single(await List(a, Day, Day)).Status);
    }

    private static Task<List<PlannedSessionDto>> Sessions(HttpClient client, DateOnly from, DateOnly to) =>
        client.GetFromJsonAsync<List<PlannedSessionDto>>($"/api/planning/sessions?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}")!;

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = TextOf(result);
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return text.StartsWith('{') || text.StartsWith('[') ? JsonDocument.Parse(text).RootElement.Clone() : JsonSerializer.SerializeToElement(text);
    }

    private static async Task<string> Error(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        Assert.True(result.IsError, $"{tool} should have failed: {TextOf(result)}");
        return TextOf(result);
    }

    private static Dictionary<string, object?> Json(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));

    private static string TextOf(CallToolResult result) =>
        string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
