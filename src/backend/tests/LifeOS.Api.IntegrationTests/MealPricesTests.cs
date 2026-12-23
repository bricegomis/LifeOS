using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Budget;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Products;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Food.Stores;
using LifeOS.Api.Planning;
using LifeOS.Application.Budget;
using LifeOS.Application.Food.Contracts;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0047: planned meals priced from the app's prices, else from Claude's estimate; the usual product of a food; the envelope.</summary>
[Collection(PostgresCollection.Name)]
public sealed class MealPricesTests(PostgresContainerFixture postgres)
{
    private const string Meals = "/api/planning/meals";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);

    private static async Task<Guid> Food(HttpClient http, string name) =>
        (await Read<FoodItemDto>(await http.PostAsJsonAsync("/api/food/foods", new FoodRequest(name, "100 g", null, Family: "fish")))).Id;

    private static async Task<Guid> Store(HttpClient http, string name) =>
        (await Read<JsonElement>(await http.PostAsJsonAsync("/api/food/stores", new { name, address = "", isOrganic = true, isLocal = true }))).GetProperty("id").GetGuid();

    private static async Task<Guid> Product(HttpClient http, Guid food, string name, decimal quantity, string unit, Guid store, decimal price, DateOnly on)
    {
        var product = await Read<ProductDto>(await http.PostAsJsonAsync("/api/food/products", new ProductRequest(food, name, quantity, unit)));
        await Read<ProductDto>(await http.PostAsJsonAsync($"/api/food/products/{product.Id}/prices", new PriceRequest(store, price, on)));
        return product.Id;
    }

    [Fact]
    public async Task A_meal_is_computed_from_the_usual_price_else_estimated_else_without_a_price()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var (biocoop, leclerc) = (await Store(http, "Biocoop"), await Store(http, "Leclerc"));
        var sardines = await Food(http, "Sardines");
        var lentils = await Food(http, "Lentilles corail");
        var organic = await Product(http, sardines, "Sardines bio", 135, "g", biocoop, 3.36m, Today.AddDays(-10));
        var cheap = await Product(http, sardines, "Sardines premier prix", 135, "g", leclerc, 1.35m, Today.AddDays(-1));
        var recipe = await Read<RecipeDto>(await http.PostAsJsonAsync("/api/food/recipes", new CreateRecipeRequest("Dhal", 4, 30)));
        await Read<RecipeDto>(await http.PostAsJsonAsync($"/api/food/recipes/{recipe.Id}/ingredients", new AddRecipeIngredientRequest(lentils, 400, "g")));

        var meal = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Today, "lunch", Elements:
        [
            new MealElementInput("food", FoodId: sardines, Quantity: 135, Unit: "g"),
            new MealElementInput("recipe", RecipeId: recipe.Id, Quantity: 2, EstimatedCost: 1.10m, EstimateNote: "2 portions"),
            new MealElementInput("text", Text: "Riz", EstimatedCost: 0.35m, EstimateNote: "environ 80 g cru"),
            new MealElementInput("choose", Role: "vegetable"),
        ])));

        // Without a mark, the latest price counts; the recipe lacks a price, so Claude's estimate stands and names what is missing.
        Assert.Equal(("computed", 1.35m, "Leclerc", false), (meal.Elements[0].Cost!.Source, meal.Elements[0].Cost!.Amount, meal.Elements[0].Cost!.StoreName, meal.Elements[0].Cost!.Usual));
        Assert.Equal(("estimated", 1.10m), (meal.Elements[1].Cost!.Source, meal.Elements[1].Cost!.Amount));
        Assert.Equal(["Lentilles corail"], meal.Elements[1].Cost!.MissingPrices);
        Assert.Equal(("estimated", "environ 80 g cru"), (meal.Elements[2].Cost!.Source, meal.Elements[2].EstimateNote));
        Assert.Equal("none", meal.Elements[3].Cost!.Source);
        Assert.Equal(new MealCostDto(2.80m, 1.35m, 1.45m, 1), meal.Cost);

        // The usual product, one per food; a new price of the missing food turns the estimate into a computed price.
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PutAsJsonAsync($"/api/food/products/{organic}/usual", new UsualProductRequest(leclerc))).StatusCode);
        await Read<ProductDto>(await http.PutAsJsonAsync($"/api/food/products/{cheap}/usual", new UsualProductRequest(leclerc)));
        await Read<ProductDto>(await http.PutAsJsonAsync($"/api/food/products/{organic}/usual", new UsualProductRequest(biocoop)));
        var products = (await http.GetFromJsonAsync<List<ProductDto>>($"/api/food/products?foodId={sardines}"))!;
        Assert.Equal(organic, Assert.Single(products, p => p.ReferenceStoreId is not null).Id);
        await Product(http, lentils, "Lentilles 500 g", 500, "g", biocoop, 3m, Today);
        meal = await Read<PlannedMealDto>(await http.GetAsync($"{Meals}/{meal.Id}"));
        Assert.Equal((3.36m, true), (meal.Elements[0].Cost!.Amount, meal.Elements[0].Cost!.Usual));
        Assert.Equal(("computed", 1.20m), (meal.Elements[1].Cost!.Source, meal.Elements[1].Cost!.Amount));

        // While editing: priced without saving, never on another household's foods.
        var elements = new MealPricesRequest([new MealElementInput("food", FoodId: sardines, Quantity: 270, Unit: "g"), new MealElementInput("recipe", RecipeId: recipe.Id, Quantity: 4)]);
        var prices = await Read<List<MealElementCostDto>>(await http.PostAsJsonAsync("/api/planning/meal-prices", elements));
        Assert.Equal([6.72m, 2.40m], prices.Select(p => p.Amount!.Value));
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        Assert.All(await Read<List<MealElementCostDto>>(await other.PostAsJsonAsync("/api/planning/meal-prices", elements)), p => Assert.Equal("none", p.Source));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/food/products/{organic}/usual", new UsualProductRequest(biocoop))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await http.DeleteAsync($"/api/food/products/{organic}/usual")).StatusCode);
        meal = await Read<PlannedMealDto>(await http.GetAsync($"{Meals}/{meal.Id}"));
        Assert.Equal(1.35m, meal.Elements[0].Cost!.Amount);
    }

    [Fact]
    public async Task Claude_estimates_what_it_proposes_and_the_chosen_envelope_shows_the_accepted_meals()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();
        var line = await Read<BudgetLineDto>(await http.PostAsJsonAsync("/api/budget/lines", new BudgetLineRequest("Courses", "Alimentation", "envelope", Amount: 800)));
        var result = await mcp.CallToolAsync("propose_meals", new Dictionary<string, object?>
        {
            ["explanation"] = "Simple.",
            ["meals"] = JsonSerializer.SerializeToElement(new[]
            {
                new { date = Today, moment = "dinner", elements = new object[] { new { kind = "text", text = "Omelette", estimatedCost = 1.97, estimateNote = "3 œufs" }, new { kind = "text", text = "Salade" } } },
            }),
        });
        var text = string.Join("", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
        Assert.True(result.IsError != true, text);
        var proposal = JsonDocument.Parse(text).RootElement;
        Assert.Equal(1.97m, proposal.GetProperty("meals")[0].GetProperty("cost").GetProperty("estimated").GetDecimal());

        var month = (await http.GetFromJsonAsync<BudgetMonthDto>($"/api/budget/months/{Today:yyyy-MM}"))!;
        Assert.Empty(month.MealWeeks);
        var shown = await Read<BudgetLineDto>(await http.PutAsJsonAsync($"/api/budget/lines/{line.Id}",
            new BudgetLineRequest("Courses", "Alimentation", "envelope", Amount: 800, ShowsMeals: true)));
        Assert.Equal((true, 800m), (shown.ShowsMeals, shown.Planned));
        // A proposal not accepted is not a planned meal.
        Assert.Empty((await http.GetFromJsonAsync<BudgetMonthDto>($"/api/budget/months/{Today:yyyy-MM}"))!.MealWeeks);
        await Read<PlannedMealDto>(await http.PostAsync($"{Meals}/{proposal.GetProperty("meals")[0].GetProperty("id").GetGuid()}/accept", null));
        var week = Assert.Single((await http.GetFromJsonAsync<BudgetMonthDto>($"/api/budget/months/{Today:yyyy-MM}"))!.MealWeeks);
        Assert.Equal((0m, 1.97m, 1, 1), (week.Computed, week.Estimated, week.Meals, week.Incomplete));
        Assert.True(week.From <= Today && week.To >= Today && week.From.DayOfWeek == DayOfWeek.Monday);
    }
}
