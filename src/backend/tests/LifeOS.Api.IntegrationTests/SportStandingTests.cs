using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Households;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports;
using LifeOS.Domain.Sports;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0045: « Où j'en suis » is computed from the sessions of one profile; only the reason of a stop is stored.</summary>
[Collection(PostgresCollection.Name)]
public sealed class SportStandingTests(PostgresContainerFixture postgres)
{
    private static readonly DateOnly Today = SportClock.Today(TimeProvider.System);

    private static async Task Run(HttpClient client, int daysAgo, decimal km) =>
        (await client.PostAsJsonAsync("/api/sport/sessions", new SportSessionRequest(null, Today.AddDays(-daysAgo), new TimeOnly(0, 0), new TimeOnly(0, 50),
            "running", null, null, km, null, null, null, null, null, null))).EnsureSuccessStatusCode();

    private static async Task<SportStandingDto> Standing(HttpClient client) =>
        (await client.GetFromJsonAsync<SportStandingDto>("/api/sport/standing"))!;

    [Fact]
    public async Task The_standing_reads_the_sessions_and_keeps_the_reason_of_a_stop_for_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        await Run(client, 40, 7);
        await Run(client, 32, 10.2m);
        await Run(client, 9, 6);
        await Run(client, 2, 6.4m);

        var standing = await Standing(client);
        Assert.Equal((14, 9, 9), (standing.Running.StopDays, standing.Running.Current!.Days, standing.Running.Record!.Days));
        Assert.Equal(7.0m, standing.Running.NextLongRunKm);
        var ten = standing.Running.Distances.Single(d => d.Code == "10k");
        Assert.Equal((1, 29), (ten.Runs, ten.French!.Percent));
        Assert.Null(standing.Running.Distances.Single(d => d.Code == "15k").French);
        var stop = Assert.Single(standing.Running.Stops);
        Assert.Equal((23, 46, null), (stop.Days, stop.Spike!.Percent, stop.Reason));
        Assert.Equal(26, standing.Activity.Weeks.Count);
        Assert.Null(standing.Vo2Max);

        var url = $"/api/sport/standing/stops/{stop.LastRunOn:yyyy-MM-dd}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(url, new RunningStopReasonRequest("injury"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PutAsJsonAsync(url, new RunningStopReasonRequest("injury", standing.MemberProfileId))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.GetAsync($"/api/sport/standing?profileId={standing.MemberProfileId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(url, new RunningStopReasonRequest("tired"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/sport/standing/stops/{Today:yyyy-MM-dd}", new RunningStopReasonRequest("injury"))).StatusCode);

        (await client.PutAsJsonAsync(url, new RunningStopReasonRequest("illness"))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(url, new RunningStopReasonRequest("injury"))).EnsureSuccessStatusCode();
        Assert.Equal("Blessure", Assert.Single((await Standing(client)).Running.Stops).ReasonLabel);
        Assert.Empty((await Standing(other)).Running.Stops);

        await using var mcp = await client.ConnectMcpAsync();
        var read = await Call(mcp, "get_sport_standing", []);
        Assert.Equal("injury", read.GetProperty("running").GetProperty("stops")[0].GetProperty("reason").GetString());
        Assert.Equal(0, read.GetProperty("running").GetProperty("weeks").GetArrayLength());
        var changed = await Call(mcp, "set_running_stop_reason", new() { ["lastRunOn"] = $"{stop.LastRunOn:yyyy-MM-dd}", ["reason"] = "holiday" });
        Assert.Equal("Vacances", changed.GetProperty("reasonLabel").GetString());

        (await client.DeleteAsync(url)).EnsureSuccessStatusCode();
        Assert.Null(Assert.Single((await Standing(client)).Running.Stops).Reason);
    }

    [Fact]
    public async Task The_vo2max_is_placed_by_sex_and_age_once_the_profile_says_them()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var profile = (await Standing(client)).MemberProfileId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
            var household = await db.MemberProfiles.Where(p => p.Id == profile).Select(p => p.HouseholdId).SingleAsync();
            db.Vo2MaxMeasures.Add(Vo2MaxMeasure.Create(household, profile, Today.AddDays(-90), "running", 43.6m, Today));
            db.Vo2MaxMeasures.Add(Vo2MaxMeasure.Create(household, profile, Today.AddDays(-1), "running", 49.8m, Today));
            await db.SaveChangesAsync();
        }
        var unknown = (await Standing(client)).Vo2Max!;
        Assert.Equal((49.8m, 49.8m, 43.6m, false), (unknown.Value, unknown.Best, unknown.First, unknown.ProfileComplete));
        Assert.Null(unknown.Position);

        (await client.PutAsJsonAsync($"/api/households/profiles/{profile}", new UpdateMemberProfileRequest("Moi", 1, "homme", Today.AddYears(-45))))
            .EnsureSuccessStatusCode();
        var placed = (await Standing(client)).Vo2Max!.Position!;
        Assert.Equal((40, 50, 34.8m, 49.5m), (placed.AgeFrom, placed.AgeTo, placed.P50, placed.P90));
        Assert.InRange(placed.Percentile, 90, 91);
    }

    [Fact]
    public void The_shipped_figures_are_complete_and_name_their_sources()
    {
        var data = new StandingReferenceData();
        var r = data.Reference;
        Assert.All(r.Distances, d => Assert.Contains(RunningStanding.Ladder, l => l.Code == d.Code));
        Assert.All(new[] { r.DistancesSource, r.LongRunSource, r.WeeklyMinutesSource, r.ActivitySource, r.Vo2MaxSource },
            s => Assert.True(s.Url.StartsWith("https://", StringComparison.Ordinal) && s.Title.Length > 0 && s.Note.Length > 0));
        Assert.Equal(14, r.Vo2Max.Bands.Count);
        Assert.All(r.Vo2Max.Bands, b =>
        {
            Assert.Equal(r.Vo2Max.Percentiles.Count, b.Values.Count);
            Assert.Equal(b.Values.Order(), b.Values);
        });
        Assert.Equal(50, data.Position(28.3m, "femme", 30)!.Percentile);
        Assert.Equal(0.2m, data.Position(5, "homme", 85)!.Percentile);
        Assert.Equal(99.8m, data.Position(90, "homme", 20)!.Percentile);
        Assert.Null(data.Position(40, "homme", 19));
        Assert.Null(data.Position(40, null, 40));
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        var text = string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
