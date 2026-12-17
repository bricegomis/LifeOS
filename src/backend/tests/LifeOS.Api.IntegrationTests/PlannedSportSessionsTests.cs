using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Authentication;
using LifeOS.Api.Households;
using LifeOS.Api.Planning;
using LifeOS.Api.Sports;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Sports.Contracts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0036, lot 1: planned sport sessions validated by Garmin, by a routine pass or by hand; proposals; Claude's tools.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PlannedSportSessionsTests(PostgresContainerFixture postgres)
{
    private const string Sessions = "/api/planning/sessions";
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly Yesterday = Today.AddDays(-1);
    /// <summary>A Monday a few weeks ahead, so the whole week is to come.</summary>
    private static readonly DateOnly Monday = Today.AddDays(28 - ((int)Today.DayOfWeek + 6) % 7);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static Task<List<PlannedSessionDto>> List(HttpClient client, DateOnly from, DateOnly to, bool decided = false) =>
        client.GetFromJsonAsync<List<PlannedSessionDto>>($"{Sessions}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&decided={decided}")!;

    private static async Task<PlannedSessionDto> One(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PlannedSessionDto>($"{Sessions}/{id}"))!;

    private static GarminActivityRequest Activity(string type, DateOnly day, int hourUtc, double minutes, double meters) =>
        new(type, type, new DateTimeOffset(day.ToDateTime(new TimeOnly(hourUtc, 14)), TimeSpan.Zero), minutes * 60, minutes * 60 + 40,
            meters, 41, 331, 133, 150, 2.78, 2.7, 0.8, 70, 75, [180, 540, 840, 120, 0], JsonDocument.Parse("{\"activityId\":1}").RootElement);

    private static async Task<HttpClient> ServiceAsync(LifeOSApiFactory factory, HttpClient user)
    {
        var token = await Read<CreatedImportTokenDto>(await user.PostAsJsonAsync("/api/account/import-tokens", new ImportTokenRequest(null, null)));
        var service = factory.CreateClient();
        service.DefaultRequestHeaders.Add(ImportTokenAuthentication.HeaderName, token.Token);
        return service;
    }

    [Fact]
    public async Task The_week_lists_done_sessions_that_validate_no_planned_session_and_only_those()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var service = await ServiceAsync(factory, http);

        // A planned evening ride, validated by the Garmin ride; the planned session keeps its state.
        var ride = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions,
            new PlannedSessionRequest(Yesterday, new TimeOnly(18, 0), 30, "cycling")));
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/301", Activity("road_biking", Yesterday, 16, 25, 9000))).EnsureSuccessStatusCode();
        // Not planned: a morning run, a walk, and a late run crossing midnight (21:30 UTC is 22:30 or 23:30 in Paris).
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/302", Activity("running", Yesterday, 7, 21, 3440))).EnsureSuccessStatusCode();
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/303", Activity("walking", Yesterday, 11, 30, 2500))).EnsureSuccessStatusCode();
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/304", Activity("running", Yesterday, 21, 120, 15000))).EnsureSuccessStatusCode();

        var week = (await http.GetFromJsonAsync<PlannerSportWeekDto>($"/api/planning/sport-weeks/{Yesterday:yyyy-MM-dd}"))!;
        var planned = await One(http, ride.Id);
        Assert.Equal(("done", "garmin"), (planned.State, planned.DoneBy));

        // Unplanned sessions appear, each once, on the Paris day they started; the one validating the ride does not.
        Assert.Equal(3, week.ExtraSessions.Count);
        Assert.DoesNotContain(week.ExtraSessions, s => s.Id == planned.DoneSession!.Id);
        Assert.All(week.ExtraSessions, s => Assert.Equal(("garmin", Yesterday), (s.Source, s.Date)));
        var run = week.ExtraSessions.Single(s => s.Sport == "running" && s.DurationMinutes == 21);
        Assert.Equal(3.44m, run.DistanceKm);
        Assert.Equal(7, run.StartedAt.UtcDateTime.Hour);
        var late = week.ExtraSessions.Single(s => s.DurationMinutes == 120);
        Assert.Equal(Yesterday, late.Date);
        Assert.True(late.EndedAt > late.StartedAt.AddMinutes(100));
        Assert.Contains(week.ExtraSessions, s => s.Sport == "walking");

        // They change nothing to the plan: the planned list holds the ride only, and the extras are not planned sessions.
        var plan = await List(http, Yesterday, Yesterday);
        Assert.Equal(ride.Id, Assert.Single(plan).Id);

        // Once a planned session of the same sport exists, the morning run is validated by it and leaves the extras.
        var morning = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions,
            new PlannedSessionRequest(Yesterday, new TimeOnly(8, 0), 30, "running")));
        var after = (await http.GetFromJsonAsync<PlannerSportWeekDto>($"/api/planning/sport-weeks/{Yesterday:yyyy-MM-dd}"))!;
        var morningDone = await One(http, morning.Id);
        Assert.Equal("done", morningDone.State);
        Assert.DoesNotContain(after.ExtraSessions, s => s.Id == morningDone.DoneSession!.Id);
        Assert.Equal(week.ExtraSessions.Count - 1, after.ExtraSessions.Count);
    }

    [Fact]
    public async Task Garmin_validates_the_planned_session_and_takes_over_else_the_user_decides_by_hand()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var service = await ServiceAsync(factory, http);
        var template = await Read<SportTemplateDto>(await http.PostAsJsonAsync("/api/sport/templates",
            new SportTemplateRequest("Footing 50", "running", 50, 8, 500)));

        // A template's values are copied: sport, duration rounded up to 15 minutes, distance.
        var run = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions,
            new PlannedSessionRequest(Yesterday, new TimeOnly(11, 0), TemplateId: template.Id, RemindMinutesBefore: 15)));
        Assert.Equal(("running", "Course", "Footing 50", 60, 8m, new TimeOnly(12, 0), 15),
            (run.Sport, run.SportLabel, run.TemplateName, run.DurationMinutes, run.DistanceKm, run.End, run.RemindMinutesBefore));
        var morningRide = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions,
            new PlannedSessionRequest(Yesterday, new TimeOnly(8, 0), 30, "cycling", DistanceKm: 10)));
        var eveningRide = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions,
            new PlannedSessionRequest(Yesterday, new TimeOnly(18, 0), 30, "cycling")));
        Assert.Equal("tovalidate", morningRide.State);

        // A walk is never planned; a distance only for a sport with one; a sport is needed.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0), Sport: "walking"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0), Sport: "crossfit", DistanceKm: 3))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0), Sport: "yoga"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(20, 30), 60, "running"))).StatusCode);

        // The HIIT done at 11:14 (Paris) replaces the planned run; the walk validates nothing; the ride validates only a ride.
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/201", Activity("hiit", Yesterday, 10, 40, 0))).EnsureSuccessStatusCode();
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/202", Activity("walking", Yesterday, 7, 20, 1500))).EnsureSuccessStatusCode();
        (await service.PutAsJsonAsync("/api/sport/import/garmin/activities/203", Activity("road_biking", Yesterday, 16, 25, 9000))).EnsureSuccessStatusCode();
        var day = await List(http, Yesterday, Yesterday);
        var done = day.Single(s => s.Id == run.Id);
        Assert.Equal(("done", "garmin", "crossfit", "garmin"), (done.State, done.DoneBy, done.DoneSession!.Sport, done.DoneSession.Source));
        Assert.Equal(("done", "garmin"), (day.Single(s => s.Id == eveningRide.Id).State, day.Single(s => s.Id == eveningRide.Id).DoneBy));
        Assert.Equal("tovalidate", day.Single(s => s.Id == morningRide.Id).State);

        // « Faite » creates the done session with the planned values; « Pas faite » keeps a reason; both can be forgotten.
        var marked = await Read<PlannedSessionDto>(await http.PostAsJsonAsync($"{Sessions}/{morningRide.Id}/done", new SessionDoneRequest()));
        Assert.Equal(("done", "hand", "cycling", 30, 10m, "manual"),
            (marked.State, marked.DoneBy, marked.DoneSession!.Sport, marked.DoneSession.DurationMinutes, marked.DoneSession.DistanceKm, marked.DoneSession.Source));
        var sportSessions = (await http.GetFromJsonAsync<List<SportSessionDto>>($"/api/sport/sessions?from={Yesterday:yyyy-MM-dd}&to={Yesterday:yyyy-MM-dd}"))!;
        Assert.Equal(4, sportSessions.Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Sessions}/{morningRide.Id}/done", new SessionDoneRequest())).StatusCode);
        var notDone = await Read<PlannedSessionDto>(await http.PostAsJsonAsync($"{Sessions}/{morningRide.Id}/not-done", new SessionNotDoneRequest("pluie")));
        Assert.Equal(("notdone", "pluie", null), (notDone.State, notDone.NotDoneReason, notDone.DoneSession));
        var reset = await Read<PlannedSessionDto>(await http.DeleteAsync($"{Sessions}/{morningRide.Id}/outcome"));
        // The typed session created by « Faite » stays in Sport and now matches the morning ride.
        Assert.Equal(("done", "session"), (reset.State, reset.DoneBy));

        // A session of a day to come is not marked yet.
        var later = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Monday, new TimeOnly(18, 0), 60, "running", DistanceKm: 10)));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Sessions}/{later.Id}/done", new SessionDoneRequest())).StatusCode);

        // A meal overlapping a session is a warning on both, nothing moves.
        var meal = await Read<PlannedMealDto>(await http.PostAsJsonAsync("/api/planning/meals", new PlannedMealRequest(Monday, Start: new TimeOnly(18, 30),
            Elements: [new MealElementInput("text", Text: "Omelette")])));
        Assert.Equal([later.Id], meal.SessionOverlaps);
        Assert.Equal([meal.Id], (await One(http, later.Id)).MealOverlaps);
        var moved = await Read<PlannedSessionDto>(await http.PostAsJsonAsync($"{Sessions}/{later.Id}/move", new SessionMoveRequest(Monday, new TimeOnly(17, 0), 90)));
        Assert.Equal((new TimeOnly(17, 0), new TimeOnly(18, 30)), (moved.Start, moved.End));
        Assert.Empty(moved.MealOverlaps);

        // The week of the planner: goals done / planned, the extra walk, the days bothered after a session.
        await Read<WeeklyGoalDto>(await http.PostAsJsonAsync("/api/sport/goals", new WeeklyGoalRequest(null, "volume", null, "running", "km", 30)));
        await Read<WeeklyGoalDto>(await http.PostAsJsonAsync("/api/sport/goals", new WeeklyGoalRequest(null, "sessions", null, null, null, 3, ["walking"])));
        var week = await http.GetFromJsonAsync<PlannerSportWeekDto>($"/api/planning/sport-weeks/{Monday.AddDays(3):yyyy-MM-dd}");
        Assert.Equal((Monday, Monday.AddDays(6)), (week!.Monday, week.Sunday));
        Assert.Equal((0m, 10m), (week.Goals.Single(g => g.Kind == "volume").Achieved, week.Goals.Single(g => g.Kind == "volume").Planned));
        Assert.Equal(1m, week.Goals.Single(g => g.Kind == "sessions").Planned);
        var hiit = sportSessions.Single(s => s.Sport == "crossfit");
        await Read<SportSessionDto>(await http.PutAsJsonAsync($"/api/sport/sessions/{hiit.Id}/aftermath",
            new SessionAftermathRequest(["quadriceps"], 6, 2, false, "courbatures")));
        var thisWeek = await http.GetFromJsonAsync<PlannerSportWeekDto>($"/api/planning/sport-weeks/{Today:yyyy-MM-dd}");
        if (thisWeek!.Monday <= Yesterday) Assert.Contains(thisWeek.ExtraSessions, s => s.Sport == "walking");
        Assert.Contains(thisWeek.Discomfort, d => d.Date == Today && d.SessionId == hiit.Id && d.MaxIntensity == 6);

        // A routine of the profile: done by a finished pass of that day.
        var exercise = await Read<ExerciseDto>(await http.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Gainage", "Tenir.", "hold", null)));
        var routine = (await Read<RoutineReportDto>(await http.PostAsJsonAsync("/api/sport/routines",
            new RoutineRequest(null, "Gainage du matin", null, 1, [new RoutineLineRequest(exercise.Id, 1, 30, null)], null)))).Routine;
        var planned = await Read<PlannedSessionDto>(await http.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(7, 0), 15, RoutineId: routine.Id)));
        Assert.Equal(("bodyweight", "Gainage du matin", "planned"), (planned.Sport, planned.RoutineName, planned.State));
        var pass = (await Read<RoutineReportDto>(await http.PostAsJsonAsync($"/api/sport/routines/{routine.Id}/sessions", new RoutineSessionStartRequest(null))))
            .TodaySessions.Single().Id;
        await Read<RoutineReportDto>(await http.PutAsJsonAsync($"/api/sport/routines/{routine.Id}/sessions/{pass}/exercises/{exercise.Id}", new ExerciseSetsRequest(1)));
        Assert.Equal(("done", "routine"), ((await One(http, planned.Id)).State, (await One(http, planned.Id)).DoneBy));

        // Another household sees nothing and cannot use this template or routine.
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Sessions}/{run.Id}")).StatusCode);
        Assert.Empty(await List(other, Yesterday, Today));
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0), TemplateId: template.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(Sessions, new PlannedSessionRequest(Today, new TimeOnly(9, 0), RoutineId: routine.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Sessions}/{run.Id}")).StatusCode);

        // Removing a session of the plan keeps the done session in Sport.
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Sessions}/{morningRide.Id}")).StatusCode);
        Assert.Equal(4, (await http.GetFromJsonAsync<List<SportSessionDto>>($"/api/sport/sessions?from={Yesterday:yyyy-MM-dd}&to={Yesterday:yyyy-MM-dd}"))!.Count);
    }

    [Fact]
    public async Task Claude_proposes_sessions_with_meals_and_the_user_decides_one_by_one()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();

        var proposal = await Call(mcp, "propose_sport_sessions", new()
        {
            ["explanation"] = "Deux sorties, le repas après la séance.",
            ["sessions"] = new object[]
            {
                new { date = Monday.ToString("yyyy-MM-dd"), start = "18:00", sport = "crossfit" },
                new { date = Monday.AddDays(1).ToString("yyyy-MM-dd"), start = "07:00", durationMinutes = 45, sport = "running", distanceKm = 8 },
                new { date = Monday.AddDays(2).ToString("yyyy-MM-dd"), start = "07:00", sport = "running", distanceKm = 6 },
            },
            ["meals"] = new object[] { new { date = Monday.ToString("yyyy-MM-dd"), start = "19:15", elements = new[] { new { kind = "text", text = "Bowl" } } } },
        });
        var proposalId = proposal.GetProperty("id").GetGuid();
        Assert.Equal((4, 3, 1), (proposal.GetProperty("pending").GetInt32(), proposal.GetProperty("sessions").GetArrayLength(), proposal.GetProperty("meals").GetArrayLength()));
        var ids = proposal.GetProperty("sessions").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).ToList();

        // A newer proposal expires the waiting sessions of its days; a session is never proposed in the past.
        await Call(mcp, "propose_sport_sessions", new()
        {
            ["explanation"] = "Plutôt du vélo mercredi.",
            ["sessions"] = new object[] { new { date = Monday.AddDays(2).ToString("yyyy-MM-dd"), start = "08:00", sport = "cycling" } },
        });
        Assert.Contains("passé", await Error(mcp, "propose_sport_sessions", new()
        {
            ["explanation"] = "Hier.",
            ["sessions"] = new object[] { new { date = Yesterday.ToString("yyyy-MM-dd"), start = "08:00", sport = "running" } },
        }));
        var listed = await Call(mcp, "list_meal_proposals", new());
        var first = listed.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == proposalId);
        Assert.Equal("expired", first.GetProperty("sessions").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == ids[2]).GetProperty("state").GetString());

        // Refuse one with a reason, then accept what is left, meal included.
        await Call(mcp, "refuse_proposed_meals", new() { ["proposalId"] = proposalId, ["sessionIds"] = new[] { ids[1] }, ["reason"] = "genou" });
        var decided = await Call(mcp, "accept_proposed_meals", new() { ["proposalId"] = proposalId });
        Assert.Equal((0, 2, 1, 1), (decided.GetProperty("pending").GetInt32(), decided.GetProperty("accepted").GetInt32(),
            decided.GetProperty("refused").GetInt32(), decided.GetProperty("expired").GetInt32()));
        var plan = await List(http, Monday, Monday.AddDays(6), decided: true);
        Assert.Equal(("planned", "refused", "genou"), (plan.Single(s => s.Id == ids[0]).State, plan.Single(s => s.Id == ids[1]).State,
            plan.Single(s => s.Id == ids[1]).RefuseReason));
        // The meal at 19:15 starts after the 18:00-19:00 session: no overlap.
        Assert.Empty(plan.Single(s => s.Id == ids[0]).MealOverlaps);

        // Tools on the plan, at the user's request.
        var added = await Call(mcp, "plan_sport_session", new()
        {
            ["date"] = Monday.AddDays(3).ToString("yyyy-MM-dd"), ["start"] = "07:30", ["sport"] = "running", ["distanceKm"] = 10,
            ["remindMinutesBefore"] = 60,
        });
        var addedId = added.GetProperty("id").GetGuid();
        Assert.Equal(("planned", 60), (added.GetProperty("state").GetString(), added.GetProperty("remindMinutesBefore").GetInt32()));
        Assert.Contains("venir", await Error(mcp, "mark_planned_session_done", new() { ["sessionId"] = addedId }));
        var updated = await Call(mcp, "update_planned_session", new()
        {
            ["sessionId"] = addedId, ["date"] = Monday.AddDays(4).ToString("yyyy-MM-dd"), ["start"] = "12:00", ["durationMinutes"] = 45, ["sport"] = "swimming",
        });
        Assert.Equal(("swimming", "Natation"), (updated.GetProperty("sport").GetString(), updated.GetProperty("sportLabel").GetString()));
        var week = await Call(mcp, "get_sport_planner_week", new() { ["day"] = Monday.ToString("yyyy-MM-dd") });
        Assert.Equal(Monday, DateOnly.Parse(week.GetProperty("monday").GetString()!));
        Assert.Equal(2, (await Call(mcp, "get_planned_sessions", new() { ["from"] = Monday.ToString("yyyy-MM-dd"), ["to"] = Monday.AddDays(6).ToString("yyyy-MM-dd") }))
            .EnumerateArray().Count(s => s.GetProperty("state").GetString() == "planned"));
        Assert.True((await mcp.CallToolAsync("delete_planned_session", Json(new() { ["sessionId"] = addedId }))).IsError != true);
        Assert.Contains("introuvable", await Error(mcp, "delete_planned_session", new() { ["sessionId"] = addedId }));
        Assert.Contains("refuse", await Error(mcp, "delete_planned_session", new() { ["sessionId"] = ids[1] }));
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = TextOf(result);
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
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
