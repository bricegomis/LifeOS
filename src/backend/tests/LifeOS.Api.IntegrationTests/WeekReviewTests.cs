using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0048: the week's review, its figures computed on read, the account's note and Claude's comment.</summary>
[Collection(PostgresCollection.Name)]
public sealed class WeekReviewTests(PostgresContainerFixture postgres)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly LastMonday = Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7) - 7);

    private static string Url(DateOnly monday) => $"/api/planning/reviews/{monday:yyyy-MM-dd}";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task The_week_gathers_its_figures_the_note_and_the_comment_of_its_account_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var a = factory.CreateClient().AsUser(Guid.NewGuid());
        using var b = factory.CreateClient().AsUser(Guid.NewGuid());
        await Read<PlannedMealDto>(await a.PostAsJsonAsync("/api/planning/meals",
            new PlannedMealRequest(LastMonday, "lunch", Elements: [new MealElementInput("text", Text: "Taboulé")])));
        await Read<PlannedSessionDto>(await a.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(LastMonday, new TimeOnly(17, 0), 30, "running")));

        var empty = await Read<WeekReviewDto>(await a.GetAsync(Url(LastMonday)));
        Assert.Equal(("", "", false), (empty.Note, empty.Comment, empty.Current));
        Assert.Equal((1, 0), (empty.Meals!.Planned, empty.Meals.Skipped));
        Assert.Equal((1, 0, 0), (empty.Sport!.Planned, empty.Sport.PlannedDone, empty.Sport.Sessions));
        Assert.Equal((0, null), (empty.Sleep!.Nights, empty.Sleep.AverageSeconds));
        Assert.Null(empty.Tasks!.Late);

        var noted = await Read<WeekReviewDto>(await a.PutAsJsonAsync(Url(LastMonday) + "/note", new WeekNoteRequest("  Fatigué jeudi.  ")));
        Assert.Equal("Fatigué jeudi.", noted.Note);

        await using var mcp = await a.ConnectMcpAsync();
        var written = await mcp.CallToolAsync("set_week_review_comment", new Dictionary<string, object?>
        {
            ["comment"] = JsonSerializer.SerializeToElement("Belle semaine."),
            ["day"] = JsonSerializer.SerializeToElement(LastMonday.AddDays(6).ToString("yyyy-MM-dd")),
        });
        Assert.True(written.IsError != true, string.Join("", written.Content.OfType<TextContentBlock>().Select(c => c.Text)));
        var read = await Read<WeekReviewDto>(await a.GetAsync(Url(LastMonday)));
        Assert.Equal(("Fatigué jeudi.", "Belle semaine."), (read.Note, read.Comment));
        Assert.NotNull(read.CommentedAt);

        // Another household sees nothing of it.
        var other = await Read<WeekReviewDto>(await b.GetAsync(Url(LastMonday)));
        Assert.Equal(("", "", 0), (other.Note, other.Comment, other.Meals!.Planned));

        // A week is its Monday, started, and the note has a limit.
        Assert.Equal(HttpStatusCode.BadRequest, (await a.GetAsync(Url(LastMonday.AddDays(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.GetAsync(Url(LastMonday.AddDays(14)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PutAsJsonAsync(Url(LastMonday) + "/note", new WeekNoteRequest(new string('x', 2001)))).StatusCode);
    }
}
