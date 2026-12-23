using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using Microsoft.AspNetCore.Hosting;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0037: the planner's calendar feed — a secret address Outlook subscribes to, read anonymously.</summary>
[Collection(PostgresCollection.Name)]
public sealed class CalendarFeedTests(PostgresContainerFixture postgres)
{
    private const string Feeds = "/api/planning/calendar-feeds";
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>The feed folds long lines; unfolding gives back the logical lines.</summary>
    private static async Task<string> Calendar(HttpClient anonymous, string token)
    {
        var response = await anonymous.GetAsync($"{Feeds}/{token}.ics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadAsStringAsync()).Replace("\r\n ", "");
    }

    [Fact]
    public async Task The_feed_serves_the_plan_to_an_anonymous_calendar_until_its_address_changes()
    {
        await using var root = new LifeOSApiFactory(postgres.ConnectionString);
        await using var factory = root.WithWebHostBuilder(b =>
            b.UseSetting("Auth:WebClient:RedirectUris:0", "https://lifeos.example/"));
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        using var anonymous = factory.CreateClient();

        Assert.Empty((await http.GetFromJsonAsync<List<CalendarFeedDto>>(Feeds))!);
        var food = await Read<FoodItemDto>(await http.PostAsJsonAsync("/api/food/foods", new FoodRequest("Courgette", "100 g", null, Family: "legume")));
        var recipe = await Read<RecipeDto>(await http.PostAsJsonAsync("/api/food/recipes",
            new CreateRecipeRequest("Gratin, courgettes", 40, Instructions: "Couper les courgettes.\nEnfourner 30 min.")));
        await Read<RecipeDto>(await http.PostAsJsonAsync($"/api/food/recipes/{recipe.Id}/ingredients", new AddRecipeIngredientRequest(food.Id, 500, "g")));

        // In the plan: a dinner with a recipe, « À choisir » and a ready element; a lunch « Rien à prévoir »; a run.
        await Read<PlannedMealDto>(await http.PostAsJsonAsync("/api/planning/meals", new PlannedMealRequest(Day, "dinner", Note: "Avec les voisins",
            Elements: [new MealElementInput("dish", RecipeId: recipe.Id, Share: 0.5m),
                new MealElementInput("food", FoodId: food.Id, Quantity: 3, Unit: "pièce"),
                new MealElementInput("choose", Role: "starch", Text: "du riz"),
                new MealElementInput("text", Text: "Soupe", Ready: true, ReadyNote: "faite dimanche")])));
        await Read<PlannedMealDto>(await http.PostAsJsonAsync("/api/planning/meals", new PlannedMealRequest(Day, "lunch", Nothing: true, NothingNote: "Cantine")));
        await Read<PlannedSessionDto>(await http.PostAsJsonAsync("/api/planning/sessions",
            new PlannedSessionRequest(Day, new TimeOnly(7, 0), 45, "running", DistanceKm: 8, Note: "Zone 2")));
        // Claude's proposal still waiting stays out.
        await Read<MealProposalDto>(await http.PostAsJsonAsync("/api/planning/proposals", new MealProposalRequest("Une idée",
            [new PlannedMealRequest(Day.AddDays(1), "lunch", Elements: [new MealElementInput("text", Text: "Proposition en attente")])])));

        var feed = await Read<CalendarFeedDto>(await http.PostAsync(Feeds, null));
        Assert.Equal(43, feed.Token.Length);
        Assert.Null(feed.LastReadAt);

        var ics = await Calendar(anonymous, feed.Token);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("X-WR-CALNAME:LifeOS — Semainier", ics);
        Assert.DoesNotContain("VALARM", ics);
        Assert.Contains("SUMMARY:Dîner — Gratin\\, courgettes\\, Courgette\u00a0×\u00a03\\, à choisir : féculent\\, Soupe", ics);
        // Names only (ADR 0049): the share of the dish and the count of pieces, neither the ingredients nor the preparation.
        Assert.Contains("• Gratin\\, courgettes (la moitié du plat)\\n• Courgette\u00a0×\u00a03\\n", ics);
        Assert.DoesNotContain("500 g", ics);
        Assert.DoesNotContain("Enfourner", ics);
        Assert.Contains("• À choisir : féculent (du riz)", ics);
        Assert.Contains("Déjà prêt : faite dimanche", ics);
        Assert.Contains("Note : Avec les voisins", ics);
        Assert.Contains("LOCATION:Maison", ics);
        Assert.Contains($"URL:https://lifeos.example/#/planning?date={Day:yyyy-MM-dd}", ics);
        Assert.Contains("SUMMARY:Course 45 min · 8 km", ics);
        Assert.Contains("Note : Zone 2", ics);
        Assert.DoesNotContain("Cantine", ics);
        Assert.DoesNotContain("Proposition en attente", ics);
        Assert.Equal(2, ics.Split("BEGIN:VEVENT").Length - 1);
        // The read is noted, for the settings.
        Assert.NotNull((await http.GetFromJsonAsync<List<CalendarFeedDto>>(Feeds))!.Single().LastReadAt);

        // An unknown token, a new address, then disabling: the former addresses stop answering.
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{Feeds}/{new string('a', 43)}")).StatusCode);
        var renewed = await Read<CalendarFeedDto>(await http.PostAsync(Feeds, null));
        Assert.Equal(feed.Id, renewed.Id);
        Assert.NotEqual(feed.Token, renewed.Token);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{Feeds}/{feed.Token}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"{Feeds}/{renewed.Token}")).StatusCode);

        // Another household neither sees nor disables it.
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Empty((await other.GetFromJsonAsync<List<CalendarFeedDto>>(Feeds))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Feeds}/{renewed.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Feeds}/{renewed.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{Feeds}/{renewed.Token}")).StatusCode);
        Assert.Empty((await http.GetFromJsonAsync<List<CalendarFeedDto>>(Feeds))!);
    }
}
