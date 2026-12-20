using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports.Contracts;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0040 lot 2: the WOD of a CrossFit session, its history and its comparison with the last time.</summary>
[Collection(PostgresCollection.Name)]
public sealed class SessionWodTests(PostgresContainerFixture postgres)
{
    private static SportSessionRequest Session(int hour) =>
        new(null, null, new TimeOnly(hour, 0), new TimeOnly(hour, 50), "crossfit", null, null, null, null, 8, null, null, null, "WOD");

    private static async Task<SportSessionDto> Create(HttpClient client, int hour) =>
        (await (await client.PostAsJsonAsync("/api/sport/sessions", Session(hour))).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SportSessionDto>())!;

    private static async Task<ExerciseDto> Movement(HttpClient client, string name, params string[] aliases) =>
        (await (await client.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest(name, null, "reps", null, Kind: "crossfit", Aliases: aliases)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ExerciseDto>())!;

    private static async Task<SportSessionDto> PutWod(HttpClient client, Guid session, SessionWodRequest request) =>
        (await (await client.PutAsJsonAsync($"/api/sport/sessions/{session}/wod", request)).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<SportSessionDto>())!;

    [Fact]
    public async Task A_wod_is_written_compared_with_the_last_time_of_the_same_name_and_kept_by_its_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var thruster = await Movement(client, "Thruster", "THR");
        var pullUp = await Movement(client, "Traction", "PU");
        var before = await Create(client, 7);
        var now = await Create(client, 18);

        List<WodMovementRequest> rx = [new(thruster.Id, "21-15-9", 43, false), new(pullUp.Id, "21-15-9", null, false)];
        await PutWod(client, before.Id, new SessionWodRequest("Fran", "fortime", 10, ScoreSeconds: 312, Movements: rx));
        var written = await PutWod(client, now.Id, new SessionWodRequest("fran", "fortime", 10, ScoreSeconds: 295, Movements: rx));

        Assert.Equal("4:55", written.Wod!.ScoreLabel);
        Assert.True(written.Wod.Rx);
        Assert.Equal(["Thruster", "Traction"], written.Wod.Movements.Select(m => m.ExerciseName));
        Assert.Equal(["THR"], written.Wod.Movements[0].Aliases);
        Assert.Equal(before.Id, Assert.Single(written.Wod.History).SessionId);
        Assert.True(written.Wod.Comparison!.Comparable);
        Assert.Equal("better", written.Wod.Comparison.Trend);

        // Scaled today against Rx last time: no trend.
        var scaled = await PutWod(client, now.Id, new SessionWodRequest("Fran", "fortime", 10, ScoreSeconds: 400,
            Movements: [new WodMovementRequest(thruster.Id, "21-15-9", 30, true)]));
        Assert.False(scaled.Wod!.Rx);
        Assert.False(scaled.Wod.Comparison!.Comparable);
        Assert.Null(scaled.Wod.Comparison.Trend);

        // A score outside the format, a foreign exercise and another household are refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/sessions/{now.Id}/wod",
            new SessionWodRequest("Fran", "fortime", ScoreRounds: 3))).StatusCode);
        var theirs = await Movement(other, "Burpee");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/sessions/{now.Id}/wod",
            new SessionWodRequest("Fran", "fortime", Movements: [new WodMovementRequest(theirs.Id, null, null)]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/sport/sessions/{now.Id}/wod", new SessionWodRequest("Fran", "fortime"))).StatusCode);
        Assert.Null((await (await other.GetAsync($"/api/sport/sessions/{now.Id}")).Content.ReadFromJsonAsync<SportSessionDto>())?.Wod);

        var cleared = (await (await client.DeleteAsync($"/api/sport/sessions/{now.Id}/wod")).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SportSessionDto>())!;
        Assert.Null(cleared.Wod);
    }
}
