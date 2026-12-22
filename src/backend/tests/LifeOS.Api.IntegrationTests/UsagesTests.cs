using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Households;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using LifeOS.Application.Households;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0043: each account switches off the domains it does not use.</summary>
[Collection(PostgresCollection.Name)]
public sealed class UsagesTests(PostgresContainerFixture postgres)
{
    private const string Path = "/api/households/usages";

    private static async Task<UsagesDto> Choose(HttpClient http, params string[] disabled)
    {
        var response = await http.PutAsJsonAsync(Path, new UsagesRequest(disabled));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<UsagesDto>())!;
    }

    [Fact]
    public async Task The_choice_belongs_to_the_account()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());

        var before = (await http.GetFromJsonAsync<UsagesDto>(Path))!;
        Assert.False(before.Chosen);
        Assert.Empty(before.Disabled);

        var after = await Choose(http, "sport", "screen");
        Assert.True(after.Chosen);
        Assert.Equal(["sport", "screen"], after.Disabled);
        Assert.False((await other.GetFromJsonAsync<UsagesDto>(Path))!.Chosen);

        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync(Path, new UsagesRequest(["weather"]))).StatusCode);
        Assert.Empty((await Choose(http)).Disabled);
    }

    [Fact]
    public async Task Claude_knows_what_is_off_and_proposes_nothing_there()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        var user = Guid.NewGuid();
        using var http = factory.CreateClient().AsUser(user);
        await Choose(http, "food");
        await using var claude = await http.ConnectMcpAsync();

        var household = await claude.CallToolAsync("get_household", new Dictionary<string, object?>());
        Assert.Contains("\"disabledUsages\":[\"food\"]", ((TextContentBlock)household.Content[0]).Text);

        var refused = await claude.CallToolAsync("suggest_recipe", new Dictionary<string, object?>());
        Assert.True(refused.IsError);
        Assert.Contains("désactivé cet usage", ((TextContentBlock)refused.Content[0]).Text);
        Assert.NotEqual(true, (await claude.CallToolAsync("search_recipes", new Dictionary<string, object?>())).IsError);
    }

    [Fact]
    public async Task A_switched_off_domain_leaves_the_shared_calendar()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var meal = await http.PostAsJsonAsync("/api/planning/meals",
            new PlannedMealRequest(day, "lunch", Elements: [new MealElementInput("text", Text: "Taboulé")]));
        Assert.True(meal.IsSuccessStatusCode, await meal.Content.ReadAsStringAsync());
        var feed = (await (await http.PostAsync("/api/planning/calendar-feeds/", null)).Content.ReadFromJsonAsync<CalendarFeedDto>())!;
        var address = $"/api/planning/calendar-feeds/{feed.Token}";
        Assert.Contains("Taboulé", await http.GetStringAsync(address));

        await Choose(http, "food");
        Assert.DoesNotContain("Taboulé", await http.GetStringAsync(address));
        await Choose(http);
        Assert.Contains("Taboulé", await http.GetStringAsync(address));
    }
}
