using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Products;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Planning;
using LifeOS.Application.Food.Contracts;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModelContextProtocol.Protocol;
using Testcontainers.PostgreSql;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0049: a dish keeps its name and its own ingredients, and is shared between the meals that eat it.</summary>
[Collection(PostgresCollection.Name)]
public sealed class MealDishesTests(PostgresContainerFixture postgres)
{
    private const string Meals = "/api/planning/meals";
    private static readonly DateOnly Today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).DateTime);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<Guid> Food(HttpClient http, string name) =>
        (await Read<FoodItemDto>(await http.PostAsJsonAsync("/api/food/foods", new FoodRequest(name, "100 g", null, Family: "legume")))).Id;

    private static async Task<Guid> Priced(HttpClient http, string name, decimal perKilo)
    {
        var food = await Food(http, name);
        var store = (await Read<JsonElement>(await http.PostAsJsonAsync("/api/food/stores", new { name = "Magasin " + name, address = "", isOrganic = true, isLocal = true }))).GetProperty("id").GetGuid();
        var product = await Read<ProductDto>(await http.PostAsJsonAsync("/api/food/products", new ProductRequest(food, name, 1000, "g")));
        await Read<ProductDto>(await http.PostAsJsonAsync($"/api/food/products/{product.Id}/prices", new PriceRequest(store, perKilo, Today)));
        return food;
    }

    private async Task<int> Dishes(LifeOSApiFactory factory, Guid mealFood)
    {
        await using var db = factory.CreateDbContext();
        return (await db.MealDishes.ToListAsync()).Count(d => d.Ingredients.Any(i => i.FoodItemId == mealFood));
    }

    [Fact]
    public async Task A_dish_shared_by_two_meals_is_doubled_for_both_and_leaves_the_recipe_alone()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        var (beef, salad) = (await Priced(http, "Bœuf", 10m), await Priced(http, "Salade", 4m));
        var recipe = await Read<RecipeDto>(await http.PostAsJsonAsync("/api/food/recipes", new CreateRecipeRequest("Lasagnes", 60)));
        await Read<RecipeDto>(await http.PostAsJsonAsync($"/api/food/recipes/{recipe.Id}/ingredients", new AddRecipeIngredientRequest(beef, 500, "g")));

        var first = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Today, "dinner", Elements:
            [new MealElementInput("dish", RecipeId: recipe.Id, Share: 0.5m), new MealElementInput("food", FoodId: salad, Quantity: 100, Unit: "g")])));
        var dish = first.Elements[0].Dish!;
        Assert.Equal(("Lasagnes", recipe.Id, 500m), (dish.Name, dish.RecipeId!.Value, dish.Ingredients.Single().Quantity));
        Assert.Equal((2.50m, 2.90m), (first.Elements[0].Cost!.Amount, first.Cost!.Total));
        Assert.Empty(first.DishUses);

        // The same dish the next day: one dish, each meal pays its share and knows the other.
        var second = await Read<PlannedMealDto>(await http.PostAsJsonAsync(Meals, new PlannedMealRequest(Today.AddDays(1), "lunch", Elements:
            [new MealElementInput("dish", DishId: dish.Id, Share: 0.25m)])));
        Assert.Equal((first.Id, 0.5m, "dinner"), (second.DishUses.Single().MealId, second.DishUses.Single().Share, second.DishUses.Single().Moment));
        Assert.Equal(1.25m, second.Cost!.Total);

        // Doubled from the second meal, with an ingredient more: the first follows, the recipe does not.
        second = await Read<PlannedMealDto>(await http.PutAsJsonAsync($"{Meals}/{second.Id}", new PlannedMealRequest(Today.AddDays(1), "lunch", Elements:
            [new MealElementInput("dish", DishId: dish.Id, Share: 0.25m, Ingredients: [new MealIngredientInput(beef, 1000, "g"), new MealIngredientInput(salad, 100, "g")])])));
        first = await Read<PlannedMealDto>(await http.GetAsync($"{Meals}/{first.Id}"));
        Assert.Equal([1000m, 100m], first.Elements[0].Dish!.Ingredients.Select(i => i.Quantity));
        Assert.Equal((5.20m, 2.60m), (first.Elements[0].Cost!.Amount, second.Cost!.Total));
        Assert.Equal(500, (await http.GetFromJsonAsync<RecipeDto>($"/api/food/recipes/{recipe.Id}"))!.Ingredients.Single().Quantity);

        // Priced while editing, before anything is saved.
        var prices = await Read<List<MealElementCostDto>>(await http.PostAsJsonAsync("/api/planning/meal-prices", new MealPricesRequest(
            [new MealElementInput("dish", DishId: dish.Id, Share: 1), new MealElementInput("dish", Name: "Hachis", Share: 0.5m, Ingredients: [new MealIngredientInput(beef, 200, "g")]),
                new MealElementInput("dish", DishId: dish.Id)])));
        Assert.Equal([10.40m, 1.00m, null], prices.Select(p => p.Amount));

        // What is not a dish of the household, or not one at all, is refused.
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        async Task Refused(HttpClient client, params MealElementInput[] elements) => Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(Meals, new PlannedMealRequest(Today.AddDays(3), "lunch", Elements: [.. elements]))).StatusCode);
        await Refused(other, new MealElementInput("dish", DishId: dish.Id, Share: 1));
        await Refused(other, new MealElementInput("dish", Name: "Volé", Share: 1, Ingredients: [new MealIngredientInput(beef, 1, "g")]));
        await Refused(http, new MealElementInput("dish", Share: 1));
        await Refused(http, new MealElementInput("dish", DishId: dish.Id, Share: 1.5m));
        await Refused(http, new MealElementInput("dish", DishId: dish.Id, Share: 0.5m), new MealElementInput("dish", DishId: dish.Id, Share: 0.5m));
        await Refused(http, new MealElementInput("dish", Name: "Sans aliment", Share: 1, Ingredients: [new MealIngredientInput(null, 1, "g", "Sel")]));
        await Refused(http, new MealElementInput("dish", Name: "Tasse", Share: 1, Ingredients: [new MealIngredientInput(beef, 1, "tasse")]));

        // The dish lives while a meal eats it.
        Assert.Equal(HttpStatusCode.NoContent, (await http.DeleteAsync($"{Meals}/{first.Id}")).StatusCode);
        Assert.Equal(1, await Dishes(factory, beef));
        await Read<PlannedMealDto>(await http.PutAsJsonAsync($"{Meals}/{second.Id}", new PlannedMealRequest(Today.AddDays(1), "lunch", Nothing: true)));
        Assert.Equal(0, await Dishes(factory, beef));
    }

    [Fact]
    public async Task Claude_plans_one_dish_for_two_meals_without_creating_a_recipe()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();
        var carrot = await Food(http, "Carotte");
        var result = await mcp.CallToolAsync("propose_meals", new Dictionary<string, object?>
        {
            ["explanation"] = "Un velouté pour deux repas.",
            ["meals"] = JsonSerializer.SerializeToElement(new object[]
            {
                new { date = Today, moment = "dinner", elements = new[] { new { kind = "dish", dishRef = "veloute", name = "Velouté", share = 0.5,
                    ingredients = new[] { new { foodId = carrot, quantity = 600, unit = "g" } } } } },
                new { date = Today.AddDays(1), moment = "dinner", elements = new[] { new { kind = "dish", dishRef = "veloute", share = 0.5, ready = true } } },
            }),
        });
        var text = string.Join("", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
        Assert.True(result.IsError != true, text);
        var meals = JsonDocument.Parse(text).RootElement.GetProperty("meals").EnumerateArray().ToList();
        Assert.Equal(1, meals.Select(m => m.GetProperty("elements")[0].GetProperty("dish").GetProperty("id").GetGuid()).Distinct().Count());
        Assert.Equal(meals[1].GetProperty("id").GetGuid(), meals[0].GetProperty("dishUses")[0].GetProperty("mealId").GetGuid());
        Assert.Empty((await http.GetFromJsonAsync<List<RecipeDto>>("/api/food/recipes"))!);

        // A refused meal eats nothing any more.
        await Read<PlannedMealDto>(await http.PostAsJsonAsync($"{Meals}/{meals[1].GetProperty("id").GetGuid()}/refuse", new MealRefuseRequest()));
        var kept = await Read<PlannedMealDto>(await http.PostAsync($"{Meals}/{meals[0].GetProperty("id").GetGuid()}/accept", null));
        Assert.Equal(("Velouté", 0.5m), (kept.Elements.Single().Label, kept.Elements.Single().Share));
        Assert.Empty(kept.DishUses);
    }

    [Fact]
    public async Task Meals_planned_with_portions_become_dishes_with_a_share()
    {
        await using var container = new PostgreSqlBuilder("postgres:16-alpine").WithDatabase("dishes").WithUsername("dishes").WithPassword("dishes").Build();
        await container.StartAsync();
        var options = new DbContextOptionsBuilder<LifeOSDbContext>().UseNpgsql(container.GetConnectionString()).Options;
        await using (var db = new LifeOSDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("20261223110516_WeekReviews");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO households.households ("Id", "Name", "CreatedAt", "UpdatedAt") VALUES ('00000000-0000-0000-0000-000000000001', 'Foyer', now(), now());
                INSERT INTO food.recipes ("Id", "HouseholdId", "Name", "Servings", "DurationMinutes", "Tags", "IsArchived", "CreatedAt", "UpdatedAt")
                VALUES ('00000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 'Dhal', 4, 30, '', false, now(), now());
                INSERT INTO food.meal_contents ("Id", "HouseholdId", "CreatedAt", "UpdatedAt")
                VALUES ('00000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', now(), now());
                INSERT INTO food.meal_elements ("Id", "ContentId", "HouseholdId", "Position", "Kind", "RecipeId", "Text", "Ready", "SnapshotName", "SnapshotServings", "SnapshotIngredients", "Quantity", "EstimatedCost") VALUES
                ('00000000-0000-0000-0000-000000000010', '00000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 0, 'recipe', '00000000-0000-0000-0000-000000000002', NULL, true, 'Dhal', 4, '[{{"name":"Lentilles","quantity":400,"unit":"g","foodItemId":null}}]', 2, 1.5),
                ('00000000-0000-0000-0000-000000000011', '00000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 1, 'recipe', '00000000-0000-0000-0000-000000000002', NULL, false, 'Dhal', 4, '[{{"name":"Lentilles","quantity":400,"unit":"g"}},{{"name":"Coco","quantity":100,"unit":"ml"}}]', 6, NULL),
                ('00000000-0000-0000-0000-000000000012', '00000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 2, 'recipe', '00000000-0000-0000-0000-000000000002', NULL, false, 'Dhal', 4, '[]', NULL, NULL),
                ('00000000-0000-0000-0000-000000000013', '00000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 3, 'text', NULL, 'Riz', false, NULL, NULL, '[]', NULL, NULL);
                """);
            await db.GetService<IMigrator>().MigrateAsync();
        }
        await using (var check = new LifeOSDbContext(options))
        {
            var elements = (await check.MealContents.SingleAsync()).Elements.OrderBy(e => e.Position).ToList();
            Assert.Equal(["dish", "dish", "dish", "text"], elements.Select(e => e.Kind));
            Assert.Equal([0.5m, 1m, null, null], elements.Select(e => e.Share));
            Assert.All(elements, e => Assert.Null(e.Quantity));
            Assert.Equal((true, 1.5m), (elements[0].Ready, elements[0].EstimatedCost!.Value));
            var dishes = await check.MealDishes.ToDictionaryAsync(d => d.Id);
            Assert.All(dishes.Values, d => Assert.False(d.IsEdited));
            Assert.Equal(400, dishes[elements[0].DishId!.Value].Ingredients.Single().Quantity);
            // Six portions of a dish for four: a dish half as big again, eaten whole.
            Assert.Equal([("Lentilles", 600m), ("Coco", 150m)], dishes[elements[1].DishId!.Value].Ingredients.Select(i => (i.Name, i.Quantity)));

            // Going back keeps the names.
            await check.GetService<IMigrator>().MigrateAsync("20261223110516_WeekReviews");
            Assert.Equal(["Dhal", "Dhal", "Dhal", "Riz"], await check.Database.SqlQueryRaw<string>("""SELECT "Text" AS "Value" FROM food.meal_elements ORDER BY "Position" """).ToListAsync());
        }
    }
}
