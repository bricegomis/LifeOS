using System.Text.Json;
using LifeOS.Api.Sports;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>Roadmap step 2: the Sport module is usable from a Claude conversation, for its household only.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AssistantSportToolsTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task The_assistant_logs_sessions_goals_and_challenge_sets_of_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await Connect(factory, Guid.NewGuid());
        await using var neighbour = await Connect(factory, Guid.NewGuid());

        var template = await Call(mcp, "create_sport_template", new() { ["name"] = "Footing 45 min", ["sport"] = "running", ["durationMinutes"] = 45, ["calories"] = 500, ["distanceKm"] = 8 });
        var templateId = template.GetProperty("id").GetString();
        await Call(mcp, "create_weekly_goal", new() { ["kind"] = "template", ["templateId"] = templateId, ["target"] = 2 });
        await Call(mcp, "log_sport_session", new() { ["sport"] = "running", ["startTime"] = "07:00", ["endTime"] = "07:46", ["templateId"] = templateId, ["calories"] = 520, ["effort"] = 7, ["feel"] = "strong" });

        var week = Assert.Single((await Call(mcp, "get_sport_weeks", new())).EnumerateArray());
        Assert.Equal(1, week.GetProperty("sessionCount").GetInt32());
        Assert.Equal(1, Assert.Single(week.GetProperty("goals").EnumerateArray()).GetProperty("achieved").GetDecimal());

        var challenge = await Call(mcp, "create_daily_challenge", new() { ["name"] = "Pompes", ["unit"] = "reps", ["dailyTarget"] = 100, ["jokersPerWeek"] = 1 });
        var report = await Call(mcp, "add_challenge_entry", new() { ["challengeId"] = challenge.GetProperty("id").GetString(), ["quantity"] = 30 });
        Assert.Equal(30, report.GetProperty("todayTotal").GetInt32());
        var id = challenge.GetProperty("id").GetString();
        report = await Call(mcp, "set_challenge_levels", new() { ["challengeId"] = id, ["levels"] = new[] { 140, 170 } });
        Assert.Equal(140, report.GetProperty("week").GetProperty("target").GetInt32());
        report = await Call(mcp, "change_challenge_level", new() { ["challengeId"] = id, ["target"] = 170 });
        Assert.Equal(25, report.GetProperty("todayTarget").GetInt32());
        Assert.Contains("introuvable", await Error(neighbour, "change_challenge_level", new() { ["challengeId"] = id, ["target"] = 140 }));
        await mcp.CallToolAsync("pause_daily_challenges", new Dictionary<string, object?>());
        report = Assert.Single((await Call(mcp, "list_daily_challenges", new())).EnumerateArray());
        Assert.Equal(JsonValueKind.String, report.GetProperty("pausedSince").ValueKind);
        await mcp.CallToolAsync("resume_daily_challenges", new Dictionary<string, object?>());
        report = Assert.Single((await Call(mcp, "list_daily_challenges", new())).EnumerateArray());
        Assert.False(report.TryGetProperty("pausedSince", out var since) && since.ValueKind != JsonValueKind.Null);

        Assert.Contains("Sport inconnu", await Error(mcp, "log_sport_session", new() { ["sport"] = "yoga", ["startTime"] = "08:00", ["endTime"] = "08:30" }));
        Assert.Contains("introuvable", await Error(neighbour, "add_challenge_entry", new() { ["challengeId"] = challenge.GetProperty("id").GetString(), ["quantity"] = 30 }));
        Assert.Empty((await Call(neighbour, "list_daily_challenges", new())).EnumerateArray());
        Assert.Empty((await Call(neighbour, "list_sport_templates", new())).EnumerateArray());
    }

    [Fact]
    public async Task The_assistant_builds_a_routine_and_ticks_its_exercises_for_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await Connect(factory, Guid.NewGuid());
        await using var neighbour = await Connect(factory, Guid.NewGuid());

        var exercise = await Call(mcp, "create_exercise", new() { ["name"] = "Chaise contre le mur", ["measure"] = "hold", ["defaultLoadKg"] = 10, ["instructions"] = "Dos plaqué au mur." });
        var exerciseId = exercise.GetProperty("id").GetString();
        Assert.Equal(10m, exercise.GetProperty("defaultLoadKg").GetDecimal());
        var routine = await Call(mcp, "create_routine", new()
        {
            ["name"] = "Tendons", ["jokersPerWeek"] = 1,
            ["lines"] = new[] { new Dictionary<string, object?> { ["exerciseId"] = exerciseId, ["sets"] = 2, ["target"] = 45 } },
        });
        var routineId = routine.GetProperty("routine").GetProperty("id").GetString();
        Assert.Equal(7, routine.GetProperty("routine").GetProperty("days").GetArrayLength());
        Assert.Equal(10m, routine.GetProperty("routine").GetProperty("lines")[0].GetProperty("loadKg").GetDecimal());

        // One set first: the pass stays open, then the second set finishes it.
        var report = await Call(mcp, "complete_exercise", new() { ["routineId"] = routineId, ["exerciseId"] = exerciseId, ["setsDone"] = 1 });
        Assert.False(report.GetProperty("completedToday").GetBoolean());
        Assert.False((await Call(mcp, "uncomplete_exercise", new() { ["routineId"] = routineId, ["exerciseId"] = exerciseId })).GetProperty("completedToday").GetBoolean());
        report = await Call(mcp, "complete_exercise", new() { ["routineId"] = routineId, ["exerciseId"] = exerciseId, ["value"] = 60, ["loadKg"] = 12 });
        Assert.True(report.GetProperty("completedToday").GetBoolean());
        Assert.Equal(1, report.GetProperty("streak").GetInt32());
        var progress = await Call(mcp, "get_exercise_progress", new() { ["exerciseId"] = exerciseId });
        Assert.Equal(60, progress.GetProperty("bestValue").GetInt32());
        Assert.Equal(12m, progress.GetProperty("recent")[0].GetProperty("loadKg").GetDecimal());
        Assert.Contains("terminé", await Error(mcp, "uncomplete_exercise", new() { ["routineId"] = routineId, ["exerciseId"] = exerciseId }));

        report = await Call(mcp, "log_routine_session", new()
        {
            ["routineId"] = routineId, ["time"] = "18:30",
            ["exercises"] = new[] { new Dictionary<string, object?> { ["exerciseId"] = exerciseId } },
        });
        Assert.Equal(2, report.GetProperty("passesToday").GetInt32());
        var sessionId = report.GetProperty("todaySessions")[1].GetProperty("id").GetString();
        report = await Call(mcp, "comment_routine_session", new() { ["routineId"] = routineId, ["sessionId"] = sessionId, ["comment"] = "Le soir." });
        Assert.Equal("Le soir.", report.GetProperty("todaySessions")[1].GetProperty("comment").GetString());
        report = await Call(mcp, "delete_routine_session", new() { ["routineId"] = routineId, ["sessionId"] = sessionId });
        Assert.Equal(1, report.GetProperty("passesToday").GetInt32());

        Assert.Contains("Mesure", await Error(mcp, "create_exercise", new() { ["name"] = "Yoga", ["measure"] = "minutes" }));
        Assert.Contains("introuvable", await Error(neighbour, "complete_exercise", new() { ["routineId"] = routineId, ["exerciseId"] = exerciseId }));
        Assert.Empty((await Call(neighbour, "list_routines", new())).EnumerateArray());
        Assert.Empty((await Call(neighbour, "list_exercises", new())).GetProperty("items").EnumerateArray());
        // A light list by default (no instructions), the full card with detail = full.
        var light = await Call(mcp, "list_exercises", new());
        Assert.True(light.GetProperty("total").GetInt32() >= 1);
        Assert.DoesNotContain("\"instructions\"", light.GetRawText());
        Assert.Contains("\"instructions\"", (await Call(mcp, "list_exercises", new() { ["detail"] = "full", ["limit"] = 1 })).GetRawText());

        var found = (await Call(mcp, "search_exercises", new() { ["query"] = "rotation externe elastique" })).EnumerateArray().ToList();
        var band = found.Single(e => e.GetProperty("shared").GetBoolean());
        Assert.Equal("Rotation externe à l'élastique", (await Call(mcp, "get_exercise", new() { ["exerciseId"] = band.GetProperty("id").GetString() }))
            .GetProperty("name").GetString());
        await mcp.CallToolAsync("set_exercise_favorite", Json(new() { ["exerciseId"] = band.GetProperty("id").GetString() }));
        var favorite = Assert.Single((await Call(mcp, "search_exercises", new() { ["favoritesOnly"] = true })).EnumerateArray());
        Assert.True(favorite.GetProperty("favorite").GetBoolean());
        await mcp.CallToolAsync("set_exercise_favorite", Json(new() { ["exerciseId"] = band.GetProperty("id").GetString(), ["favorite"] = false }));
        Assert.Empty((await Call(mcp, "search_exercises", new() { ["favoritesOnly"] = true })).EnumerateArray());
        Assert.Contains("commun", await Error(mcp, "describe_exercise", new() { ["exerciseId"] = band.GetProperty("id").GetString(), ["kind"] = "core" }));
    }

    private static async Task<McpClient> Connect(WebApplicationFactory<Program> factory, Guid user)
    {
        return await factory.CreateClient().AsUser(user).ConnectMcpAsync();
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = Text(result);
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<string> Error(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        Assert.True(result.IsError, $"{tool} should have failed: {Text(result)}");
        return Text(result);
    }

    private static Dictionary<string, object?> Json(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));

    private static string Text(CallToolResult result) =>
        string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
