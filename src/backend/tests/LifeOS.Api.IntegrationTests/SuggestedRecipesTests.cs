using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Food.Reviews;
using LifeOS.Application.Food.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0030: recipes suggested by Claude, accepted, edited or rejected by the user; only library recipes are published.</summary>
[Collection(PostgresCollection.Name)]
public sealed class SuggestedRecipesTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<Guid> Food(HttpClient client, string name) =>
        (await Read<FoodItemDto>(await client.PostAsJsonAsync("/api/food/foods", new FoodRequest(name, "100 g", null, Family: "legume")))).Id;

    private static async Task<Guid> Profile(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/households/members")).GetProperty("memberProfiles")[0].GetProperty("id").GetGuid();

    private static Task<List<RecipeDto>> List(HttpClient client, string state = "") =>
        client.GetFromJsonAsync<List<RecipeDto>>($"/api/food/recipes{(state == "" ? "" : "?state=" + state)}")!;

    [Fact]
    public async Task Claude_suggests_with_library_foods_and_the_user_accepts_or_rejects()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();
        var lentils = await Food(http, "Lentilles corail");
        var oldFood = await Food(http, "Fenouil");
        (await http.DeleteAsync($"/api/food/foods/{oldFood}")).EnsureSuccessStatusCode();
        var profile = await Profile(http);
        await Read<RecipeDto>(await http.PostAsJsonAsync("/api/food/recipes", new CreateRecipeRequest("Soupe", 2, 20)));

        var tools = (await mcp.ListToolsAsync()).Select(t => t.Name).ToList();
        Assert.Contains("suggest_recipe", tools);
        Assert.Contains("reject_recipe_suggestion", tools);

        // Only active foods of the library, at least one ingredient, profiles of the household.
        var line = new { foodId = lentils, quantity = 80, unit = "g" };
        Assert.Contains("aliment actif", await Error(mcp, "suggest_recipe", new()
        {
            ["name"] = "Fenouil rôti", ["servings"] = 2, ["reason"] = "x", ["ingredients"] = new[] { new { foodId = oldFood, quantity = 200, unit = "g" } },
        }));
        Assert.Contains("ingrédients", await Error(mcp, "suggest_recipe", new()
        {
            ["name"] = "Rien", ["servings"] = 2, ["reason"] = "x", ["ingredients"] = Array.Empty<object>(),
        }));
        Assert.Contains("profils", await Error(mcp, "suggest_recipe", new()
        {
            ["name"] = "Dhal", ["servings"] = 2, ["reason"] = "x", ["ingredients"] = new[] { line }, ["profileIds"] = new[] { Guid.NewGuid() },
        }));
        var dhal = await Call(mcp, "suggest_recipe", new()
        {
            ["name"] = "Dhal de lentilles corail", ["servings"] = 2, ["durationMinutes"] = 30, ["reason"] = "Sans gluten ; 40 g par portion, ton palier.",
            ["ingredients"] = new[] { line }, ["profileIds"] = new[] { profile },
        });
        Assert.Equal("suggested", dhal.GetProperty("state").GetString());
        Assert.Equal("Moi", dhal.GetProperty("suggestion").GetProperty("for")[0].GetProperty("name").GetString());
        var dhalId = dhal.GetProperty("id").GetGuid();
        var curry = (await Call(mcp, "suggest_recipe", new()
        {
            ["name"] = "Curry", ["servings"] = 4, ["reason"] = "Se congèle.", ["ingredients"] = new[] { line },
        })).GetProperty("id").GetGuid();

        // Suggestions stay out of the library, the reviews and the planner's contract.
        Assert.Equal(["Soupe"], (await List(http)).Select(r => r.Name));
        Assert.Equal(2, (await List(http, "suggested")).Count);
        Assert.Equal(2, await http.GetFromJsonAsync<int>("/api/food/recipes/suggested/count"));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/food/recipes?state=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsJsonAsync($"/api/food/recipes/{dhalId}/reviews",
            new SaveReviewRequest(profile, 8, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.DeleteAsync($"/api/food/recipes/{dhalId}")).StatusCode);
        Guid household;
        await using (var db = factory.CreateDbContext())
            household = await db.Recipes.Where(r => r.Id == dhalId).Select(r => r.HouseholdId).SingleAsync();
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(["Soupe"], (await scope.ServiceProvider.GetRequiredService<FoodReadContract>().RecipesAsync(household, null, default))
                .Select(r => r.Name));

        // The user edits a suggestion like any recipe, then accepts it: it keeps its suggestion.
        await Read<RecipeDto>(await http.PutAsJsonAsync($"/api/food/recipes/{dhalId}", new UpdateRecipeRequest(Servings: 3)));
        var accepted = await Read<RecipeDto>(await http.PostAsync($"/api/food/recipes/{dhalId}/accept", null));
        Assert.Equal(("library", 3, "Sans gluten ; 40 g par portion, ton palier."), (accepted.State, accepted.Servings, accepted.Suggestion!.Reason));
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync($"/api/food/recipes/{dhalId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await http.PostAsJsonAsync($"/api/food/recipes/{dhalId}/reviews", new SaveReviewRequest(profile, 8, null))).StatusCode);

        // Rejected with a reason, read back by Claude; then deleted.
        var rejected = await Call(mcp, "reject_recipe_suggestion", new() { ["recipeId"] = curry, ["reason"] = "trop épicé" });
        Assert.Equal("rejected", rejected.GetProperty("state").GetString());
        var listed = Assert.Single((await Call(mcp, "search_recipes", new() { ["state"] = "rejected" })).GetProperty("items").EnumerateArray());
        Assert.Equal("trop épicé", listed.GetProperty("rejectReason").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync($"/api/food/recipes/{curry}/reject", new RejectRecipeRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.DeleteAsync($"/api/food/recipes/{dhalId}/suggestion")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"/api/food/recipes/{curry}/suggestion")).StatusCode);
        Assert.Empty(await List(http, "rejected"));
        Assert.Equal(0, await http.GetFromJsonAsync<int>("/api/food/recipes/suggested/count"));
    }

    [Fact]
    public async Task A_household_never_answers_another_households_suggestions()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var a = factory.CreateClient().AsUser(Guid.NewGuid());
        using var b = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcpA = await a.ConnectMcpAsync();
        await using var mcpB = await b.ConnectMcpAsync();
        var lentils = await Food(a, "Lentilles corail");
        var id = (await Call(mcpA, "suggest_recipe", new()
        {
            ["name"] = "Dhal", ["servings"] = 2, ["reason"] = "x", ["ingredients"] = new[] { new { foodId = lentils, quantity = 80, unit = "g" } },
        })).GetProperty("id").GetGuid();
        // B cannot use A's food nor A's profile, nor see or answer A's suggestion.
        Assert.Contains("aliment actif", await Error(mcpB, "suggest_recipe", new()
        {
            ["name"] = "Dhal", ["servings"] = 2, ["reason"] = "x", ["ingredients"] = new[] { new { foodId = lentils, quantity = 80, unit = "g" } },
        }));
        Assert.Empty(await List(b, "suggested"));
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsync($"/api/food/recipes/{id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"/api/food/recipes/{id}/reject", new RejectRecipeRequest("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"/api/food/recipes/{id}/suggestion")).StatusCode);
        Assert.Contains("introuvable", await Error(mcpB, "accept_recipe_suggestion", new() { ["recipeId"] = id }));
        Assert.Single(await List(a, "suggested"));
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
