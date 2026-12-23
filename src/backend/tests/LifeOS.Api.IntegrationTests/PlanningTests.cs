using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0035: the meal planner — planned meals with a time and a duration, Claude's proposals decided meal by meal, rules.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PlanningTests(PostgresContainerFixture postgres)
{
    private const string Meals = "/api/planning/meals";
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<Guid> Food(HttpClient client, string name) =>
        (await Read<FoodItemDto>(await client.PostAsJsonAsync("/api/food/foods", new FoodRequest(name, "100 g", null, Family: "legume")))).Id;

    private static async Task<Guid> Recipe(HttpClient client, string name, Guid food)
    {
        var recipe = await Read<RecipeDto>(await client.PostAsJsonAsync("/api/food/recipes", new CreateRecipeRequest(name, 30)));
        await Read<RecipeDto>(await client.PostAsJsonAsync($"/api/food/recipes/{recipe.Id}/ingredients", new AddRecipeIngredientRequest(food, 400, "g")));
        return recipe.Id;
    }

    private static Task<List<PlannedMealDto>> List(HttpClient client, DateOnly from, DateOnly to, bool decided = false) =>
        client.GetFromJsonAsync<List<PlannedMealDto>>($"{Meals}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&decided={decided}")!;

    private static PlannedMealRequest Text(DateOnly date, string text, string? moment = null, TimeOnly? start = null, int? duration = null) =>
        new(date, moment, start, duration, Elements: [new MealElementInput("text", Text: text)]);

    [Fact]
    public async Task Meals_have_a_time_and_a_duration_and_swap_when_moved_onto_a_taken_moment()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var lentils = await Food(http, "Lentilles corail");
        var dhal = await Recipe(http, "Dhal", lentils);

        // The moment gives the default time and one hour; the recipe is snapshotted.
        var lunch = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Day, "lunch", Place: "work",
            Elements: [new MealElementInput("dish", RecipeId: dhal, Share: 0.5m, Role: "protein", Ready: true, ReadyNote: "batch du dimanche"),
                new MealElementInput("choose", Role: "vegetable", Text: "un légume du frigo")])));
        Assert.Equal(("lunch", new TimeOnly(12, 30), new TimeOnly(13, 30), "work"), (lunch.Moment, lunch.Start, lunch.End, lunch.Place));
        Assert.Single(lunch.ProfileIds);
        Assert.Equal("planned", lunch.State);
        var element = lunch.Elements[0];
        Assert.Equal(("Dhal", 0.5m, "Lentilles corail", true, "batch du dimanche"),
            (element.Label, element.Share, element.Dish!.Ingredients[0].Name, element.Ready, element.ReadyNote));
        Assert.Equal(("choose", "vegetable", "un légume du frigo"), (lunch.Elements[1].Kind, lunch.Elements[1].Role, lunch.Elements[1].Text));

        // Editing the recipe never rewrites the planned meal; resubmitting the dish keeps it as it was.
        await Read<RecipeDto>(await http.PutAsJsonAsync($"/api/food/recipes/{dhal}", new UpdateRecipeRequest(Name: "Dhal coco")));
        var kept = await Read<PlannedMealDto>(await http.PutAsJsonAsync($"{Meals}/{lunch.Id}", new PlannedMealRequest(Day, "lunch", Place: "home",
            Elements: [new MealElementInput("dish", DishId: element.Dish.Id, Share: 1)])));
        Assert.Equal(("Dhal", 1m, "home"), (kept.Elements.Single().Label, kept.Elements.Single().Share, kept.Place));

        // One meal per moment; the time decides the moment.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, Text(Day, "Sardines", start: new TimeOnly(13, 0)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, Text(Day, "Tard", start: new TimeOnly(20, 30)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, Text(Day, "Tôt", start: new TimeOnly(5, 45)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, Text(Day, "Pas rond", start: new TimeOnly(19, 10)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, Text(Day, "Mauvais moment", "breakfast", new TimeOnly(19, 0)))).StatusCode);
        var dinner = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(Day, "Burger", start: new TimeOnly(19, 0), duration: 45)));
        Assert.Equal("dinner", dinner.Moment);
        var nextLunch = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(Day.AddDays(1), "Sardines", "lunch")));

        // Resizing; then moving the dinner onto the next day's lunch swaps the two meals.
        var resized = await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{dinner.Id}/move", new MealMoveRequest(Day, new TimeOnly(18, 30), 90)));
        Assert.Equal((new TimeOnly(18, 30), new TimeOnly(20, 0)), (resized.Start, resized.End));
        var moved = await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{dinner.Id}/move", new MealMoveRequest(Day.AddDays(1), new TimeOnly(12, 0), 60)));
        Assert.Equal((Day.AddDays(1), "lunch"), (moved.Date, moved.Moment));
        var swapped = (await List(http, Day, Day.AddDays(1))).Single(m => m.Id == nextLunch.Id);
        Assert.Equal((Day, "dinner", new TimeOnly(18, 30), 90), (swapped.Date, swapped.Moment, swapped.Start, swapped.DurationMinutes));

        // « Rien à prévoir » drops the content; a suggested recipe or an unknown role is refused.
        var nothing = await Read<PlannedMealDto>(await http.PutAsJsonAsync($"{Meals}/{lunch.Id}", new PlannedMealRequest(Day, "lunch",
            Nothing: true, NothingNote: "au restaurant")));
        Assert.Equal((true, "au restaurant", 0), (nothing.Nothing, nothing.NothingNote, nothing.Elements.Count));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Day, "breakfast",
            Elements: [new MealElementInput("text", Text: "Pain", Role: "bread")]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Day, "breakfast",
            Elements: [new MealElementInput("dish", RecipeId: Guid.NewGuid())]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Day, "breakfast"))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Meals}/{lunch.Id}")).StatusCode);
        Assert.Equal(2, (await List(http, Day, Day.AddDays(1))).Count);
    }

    [Fact]
    public async Task Claude_proposes_meals_that_the_user_accepts_or_refuses_one_by_one()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();
        var sardines = await Food(http, "Sardines");
        var planned = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(Day, "Pâtes", "dinner")));
        var keptLunch = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(Day, "Omelette", "lunch")));

        var rules = await Call(mcp, "set_planner_rules", new() { ["text"] = "mardi soir : burger féroce" });
        Assert.Equal("mardi soir : burger féroce", rules.GetProperty("text").GetString());
        Assert.Equal("mardi soir : burger féroce", (await http.GetFromJsonAsync<PlannerRulesDto>("/api/planning/rules"))!.Text);

        Assert.Contains("même moment", await Error(mcp, "propose_meals", new()
        {
            ["explanation"] = "x",
            ["meals"] = new[] { new { date = Day, moment = "lunch", elements = new[] { new { kind = "text", text = "A" } } },
                new { date = Day, moment = "lunch", elements = new[] { new { kind = "text", text = "B" } } } },
        }));
        var proposal = await Call(mcp, "propose_meals", new()
        {
            ["explanation"] = "Sardines au travail, burger le soir.",
            ["meals"] = new object[]
            {
                new { date = Day, moment = "dinner", elements = new[] { new { kind = "text", text = "Burger féroce" } } },
                new { date = Day, moment = "lunch", place = "work", elements = new[] { new { kind = "food", foodId = sardines, role = "protein" } } },
                new { date = Day.AddDays(1), start = "08:15", elements = new[] { new { kind = "text", text = "Porridge" } } },
            },
        });
        var proposalId = proposal.GetProperty("id").GetGuid();
        Assert.Equal(3, proposal.GetProperty("pending").GetInt32());

        // The plan shows the meals and the proposed meals waiting; nothing changed yet.
        var shown = await List(http, Day, Day.AddDays(1));
        Assert.Equal(5, shown.Count);
        var burger = shown.Single(m => m.State == "pending" && m.Moment == "dinner");
        var sardineLunch = shown.Single(m => m.State == "pending" && m.Moment == "lunch");
        Assert.Equal("Sardines", sardineLunch.Elements.Single().Label);

        // Accepting replaces the meal of the moment; refusing keeps it and keeps the reason for Claude.
        var accepted = await Read<PlannedMealDto>(await http.PostAsync($"{Meals}/{burger.Id}/accept", null));
        Assert.Equal("planned", accepted.State);
        var refused = await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{sardineLunch.Id}/refuse", new MealRefuseRequest("pas de poisson cette semaine")));
        Assert.Equal(("refused", "pas de poisson cette semaine"), (refused.State, refused.RefuseReason));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"{Meals}/{sardineLunch.Id}/accept", null)).StatusCode);
        shown = await List(http, Day, Day.AddDays(1));
        Assert.DoesNotContain(shown, m => m.Id == planned.Id);
        Assert.Contains(shown, m => m.Id == keptLunch.Id && m.State == "planned");
        Assert.DoesNotContain(shown, m => m.Id == sardineLunch.Id);
        Assert.Contains(await List(http, Day, Day, decided: true), m => m.Id == sardineLunch.Id);

        // The user edits the last one, then Claude accepts the rest when asked.
        var porridge = shown.Single(m => m.State == "pending");
        await Read<PlannedMealDto>(await http.PutAsJsonAsync($"{Meals}/{porridge.Id}", Text(Day.AddDays(1), "Porridge banane", start: new TimeOnly(8, 30))));
        var decided = await Call(mcp, "accept_proposed_meals", new() { ["proposalId"] = proposalId });
        Assert.Equal((0, 2, 1), (decided.GetProperty("pending").GetInt32(), decided.GetProperty("accepted").GetInt32(), decided.GetProperty("refused").GetInt32()));
        Assert.Empty((await http.GetFromJsonAsync<List<MealProposalDto>>("/api/planning/proposals"))!);
        Assert.Contains("Plus aucun", await Error(mcp, "refuse_proposed_meals", new() { ["proposalId"] = proposalId }));

        // A newer proposal expires the meals still waiting at the same moments.
        var first = (await Call(mcp, "propose_meals", new()
        {
            ["explanation"] = "Une idée.", ["meals"] = new[] { new { date = Day.AddDays(2), moment = "dinner", elements = new[] { new { kind = "text", text = "Soupe" } } } },
        })).GetProperty("id").GetGuid();
        await Call(mcp, "propose_meals", new()
        {
            ["explanation"] = "Une autre.", ["meals"] = new[] { new { date = Day.AddDays(2), moment = "dinner", elements = new[] { new { kind = "text", text = "Curry" } } } },
        });
        var expired = (await http.GetFromJsonAsync<List<MealProposalDto>>("/api/planning/proposals?all=true"))!.Single(p => p.Id == first);
        Assert.Equal(1, expired.Expired);
        Assert.Equal("Curry", Assert.Single(await List(http, Day.AddDays(2), Day.AddDays(2))).Elements.Single().Label);

        var read = await Call(mcp, "get_planned_meals", new() { ["from"] = Day, ["to"] = Day.AddDays(2) });
        Assert.Equal(4, read.GetArrayLength());
    }

    [Fact]
    public async Task A_meal_of_today_is_noted_not_eaten_but_not_a_meal_to_come()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);
        var meal = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(today, "Soupe", "dinner")));
        Assert.False(meal.Skipped);
        Assert.True((await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{meal.Id}/skipped", new MealSkippedRequest(true)))).Skipped);
        Assert.Contains(await List(http, today, today), m => m.Id == meal.Id && m.Skipped);
        Assert.False((await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{meal.Id}/skipped", new MealSkippedRequest(false)))).Skipped);

        var later = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, Text(today.AddDays(2), "Gratin", "lunch")));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Meals}/{later.Id}/skipped", new MealSkippedRequest(true))).StatusCode);
        var proposal = await Read<MealProposalDto>(await http.PostAsJsonAsync("/api/planning/proposals",
            new MealProposalRequest("x", [Text(today, "Omelette", "lunch")])));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"{Meals}/{proposal.Meals[0].Id}/skipped", new MealSkippedRequest(true))).StatusCode);
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Meals}/{meal.Id}/skipped", new MealSkippedRequest(true))).StatusCode);
    }

    [Fact]
    public async Task A_household_never_sees_nor_changes_another_households_plan()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var a = factory.CreateClient().AsUser(Guid.NewGuid());
        using var b = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcpB = await b.ConnectMcpAsync();
        var food = await Food(a, "Riz");
        var meal = await Read<PlannedMealDto>(await a.PostAsJsonAsync(Meals, Text(Day, "Riz cantonais", "lunch")));
        var proposal = await Read<MealProposalDto>(await a.PostAsJsonAsync("/api/planning/proposals",
            new MealProposalRequest("x", [Text(Day, "Riz", "dinner")])));
        await Read<PlannerRulesDto>(await a.PutAsJsonAsync("/api/planning/rules", new PlannerRulesRequest("secret")));

        Assert.Empty(await List(b, Day, Day));
        Assert.Equal("", (await b.GetFromJsonAsync<PlannerRulesDto>("/api/planning/rules"))!.Text);
        Assert.Empty((await b.GetFromJsonAsync<List<MealProposalDto>>("/api/planning/proposals?all=true"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"{Meals}/{meal.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Meals}/{meal.Id}", Text(Day, "x", "lunch"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{Meals}/{meal.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsync($"{Meals}/{proposal.Meals[0].Id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/api/planning/proposals/{proposal.Id}/accept", new ProposalDecisionRequest())).StatusCode);
        Assert.Contains("introuvable", await Error(mcpB, "accept_proposed_meals", new() { ["proposalId"] = proposal.Id }));
        // B cannot plan A's food.
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync(Meals, new PlannedMealRequest(Day, "lunch",
            Elements: [new MealElementInput("food", FoodId: food)]))).StatusCode);
        Assert.Equal(2, (await List(a, Day, Day)).Count);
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
