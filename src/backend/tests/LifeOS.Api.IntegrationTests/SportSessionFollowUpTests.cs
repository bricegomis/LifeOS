using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports.Contracts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0036 lot 0: notes, photos, loads and results, « Suites de la séance », growing volume goals and guidelines.</summary>
[Collection(PostgresCollection.Name)]
public sealed class SportSessionFollowUpTests(PostgresContainerFixture postgres)
{
    private static SportSessionRequest Wod(int hour, string notes = "WOD") =>
        new(null, null, new TimeOnly(hour, 0), new TimeOnly(hour, 50), "crossfit", null, null, null, null, 8, null, null, null, notes);

    private static async Task<SportSessionDto> Create(HttpClient client, SportSessionRequest request) =>
        (await (await client.PostAsJsonAsync("/api/sport/sessions", request)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SportSessionDto>())!;

    private static async Task<ExerciseDto> Exercise(HttpClient client, string name) =>
        (await (await client.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest(name, null, "reps", 20)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ExerciseDto>())!;

    private static MultipartFormDataContent Png()
    {
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 1];
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(png);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "board.png");
        return form;
    }

    [Fact]
    public async Task A_done_session_gets_notes_photos_loads_with_the_last_time_and_one_aftermath_sheet_for_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var squat = await Exercise(client, "Back squat");
        var earlier = await Create(client, Wod(7));
        var session = await Create(client, Wod(18));

        (await client.PutAsJsonAsync($"/api/sport/sessions/{earlier.Id}/loads",
            new SessionLoadsRequest([new SessionLoadRequest(squat.Id, 37.5m, 5, 8, null)]))).EnsureSuccessStatusCode();
        var loaded = (await (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/loads",
            new SessionLoadsRequest([new SessionLoadRequest(squat.Id, 40, 5, 8, "dur"), new SessionLoadRequest(squat.Id, null, 1, 20, null)])))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Equal(2, loaded.LoadCount);
        var first = loaded.Loads![0];
        Assert.Equal("Back squat", first.ExerciseName);
        Assert.Equal(37.5m, first.Last!.LoadKg);
        Assert.Equal(earlier.Id, first.Last.SessionId);
        Assert.Equal(2.5m, first.LoadDeltaKg);
        Assert.Null(loaded.Loads[1].LoadDeltaKg);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/loads",
            new SessionLoadsRequest([new SessionLoadRequest(Guid.NewGuid(), 40, null, null, null)]))).StatusCode);
        var theirs = await Exercise(other, "Thruster");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/loads",
            new SessionLoadsRequest([new SessionLoadRequest(theirs.Id, 40, null, null, null)]))).StatusCode);

        var noted = (await (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/notes", new SportSessionNotesRequest("Fentes et squats")))
            .Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Equal("Fentes et squats", noted.Notes);

        var withPhoto = (await (await client.PostAsync($"/api/sport/sessions/{session.Id}/photos", Png())).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<SportSessionDto>())!;
        var photo = Assert.Single(withPhoto.Photos!);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/sport/sessions/{session.Id}/photos/{photo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/sport/sessions/{session.Id}/photos/{photo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/sport/sessions/{session.Id}/photos", Png())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/notes", new SportSessionNotesRequest("x"))).StatusCode);

        var sheet = new SessionAftermathRequest(["glutes", "quadriceps"], 8, 3, true, "escaliers difficiles");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/aftermath", sheet)).StatusCode);
        var sore = (await (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/aftermath", sheet)).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Equal(["Fessiers", "Quadriceps"], sore.Aftermath!.ZoneLabels);
        Assert.Equal(session.Date.AddDays(3), sore.Aftermath.LastDay);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/sessions/{session.Id}/aftermath",
            sheet with { Zones = ["knees"] })).StatusCode);

        var listed = (await client.GetFromJsonAsync<List<SportSessionDto>>($"/api/sport/sessions?from={session.Date:yyyy-MM-dd}&to={session.Date:yyyy-MM-dd}"))!;
        var row = listed.Single(s => s.Id == session.Id);
        Assert.Equal((1, 2, 8), (row.PhotoCount, row.LoadCount, row.Aftermath!.MaxIntensity));
        Assert.Null(row.Loads);

        var cleared = (await (await client.DeleteAsync($"/api/sport/sessions/{session.Id}/aftermath")).Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Null(cleared.Aftermath);
        var removed = (await (await client.DeleteAsync($"/api/sport/sessions/{session.Id}/photos/{photo.Id}")).Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Empty(removed.Photos!);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/sport/sessions/{session.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_running_volume_goal_grows_each_week_and_guidelines_belong_to_the_profile()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var created = await client.PostAsJsonAsync("/api/sport/goals", new WeeklyGoalRequest(null, "volume", null, "running", "km", 30, null, 5));
        var goal = (await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<WeeklyGoalDto>())!;
        Assert.Equal(5m, goal.GrowthPercent);
        Assert.Equal("Course · 30 km, +5 % par semaine", goal.Label);
        (await client.PostAsJsonAsync("/api/sport/sessions", new SportSessionRequest(null, null, new TimeOnly(7, 0), new TimeOnly(7, 50),
            "walking", null, null, 6, null, null, null, null, null, null))).EnsureSuccessStatusCode();
        var week = Assert.Single((await client.GetFromJsonAsync<List<WeekReportDto>>("/api/sport/weeks"))!);
        var progress = Assert.Single(week.Goals);
        Assert.Equal((30m, 0m), (progress.Target, progress.Achieved));

        var empty = (await client.GetFromJsonAsync<SportGuidelinesDto>("/api/sport/guidelines"))!;
        Assert.Equal(("", null), (empty.Text, empty.UpdatedBy));
        var saved = (await (await client.PutAsJsonAsync("/api/sport/guidelines", new SportGuidelinesRequest(null, " Jambes jamais à moins de 48 h d'un footing ")))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SportGuidelinesDto>())!;
        Assert.Equal(("Jambes jamais à moins de 48 h d'un footing", "user"), (saved.Text, saved.UpdatedBy));
        Assert.Equal("", (await other.GetFromJsonAsync<SportGuidelinesDto>("/api/sport/guidelines"))!.Text);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PutAsJsonAsync("/api/sport/guidelines",
            new SportGuidelinesRequest(saved.MemberProfileId, "volé"))).StatusCode);
    }

    [Fact]
    public async Task Claude_notes_loads_aftermath_and_guidelines_and_reads_a_session_photo()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await client.ConnectMcpAsync();
        var squat = await Exercise(client, "Back squat");
        var session = await Create(client, Wod(18));
        var photo = Assert.Single((await (await client.PostAsync($"/api/sport/sessions/{session.Id}/photos", Png())).Content
            .ReadFromJsonAsync<SportSessionDto>())!.Photos!);

        var loads = await Call(mcp, "set_sport_session_loads", new()
        {
            ["sessionId"] = session.Id, ["loads"] = new[] { new { exerciseId = squat.Id, loadKg = 40, sets = 5, reps = 8 } },
        });
        Assert.Equal("Back squat", Assert.Single(loads.GetProperty("loads").EnumerateArray()).GetProperty("exerciseName").GetString());
        var sore = await Call(mcp, "set_sport_session_aftermath", new()
        {
            ["sessionId"] = session.Id, ["zones"] = new[] { "hamstrings" }, ["maxIntensity"] = 6, ["days"] = 2,
        });
        Assert.Equal(2, sore.GetProperty("aftermath").GetProperty("days").GetInt32());
        var notes = await Call(mcp, "set_sport_session_notes", new() { ["sessionId"] = session.Id, ["notes"] = "Murph allégé" });
        Assert.Equal("Murph allégé", notes.GetProperty("notes").GetString());

        var image = await mcp.CallToolAsync("get_sport_session_photo", Json(new() { ["sessionId"] = session.Id, ["photoId"] = photo.Id }));
        Assert.True(image.IsError != true);
        Assert.Single(image.Content.OfType<ImageContentBlock>());

        var rules = await Call(mcp, "set_sport_guidelines", new() { ["text"] = "Un jour de repos le dimanche" });
        Assert.Equal("assistant", rules.GetProperty("updatedBy").GetString());
        Assert.Equal("Un jour de repos le dimanche", (await Call(mcp, "get_sport_guidelines", new())).GetProperty("text").GetString());
        var goal = await Call(mcp, "create_weekly_goal", new()
        {
            ["kind"] = "volume", ["sport"] = "running", ["unit"] = "km", ["target"] = 30, ["growthPercent"] = 5,
        });
        Assert.Equal(5m, goal.GetProperty("growthPercent").GetDecimal());
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static Dictionary<string, object?> Json(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));
}
