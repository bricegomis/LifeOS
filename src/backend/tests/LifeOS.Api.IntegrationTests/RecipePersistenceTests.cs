using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Recipes;

namespace LifeOS.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class RecipePersistenceTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task Recipe_crud_is_persistent_and_household_scoped()
    {
        var userA = Guid.NewGuid();
        await using (var factory = new LifeOSApiFactory(postgres.ConnectionString))
        {
            using var client = factory.CreateClient().AsUser(userA);
            using var otherHousehold = factory.CreateClient().AsUser(Guid.NewGuid());
            var foodResponse = await client.PostAsJsonAsync("/api/food/foods",
                new { name = "Lentilles", family = "legume", referenceUnit = "100 g", nutrition = (object?)null });
            foodResponse.EnsureSuccessStatusCode();
            var food = (await foodResponse.Content.ReadFromJsonAsync<FoodItemDto>())!;
            var recipeResponse = await client.PostAsJsonAsync("/api/food/recipes",
                new CreateRecipeRequest("Dhal", 35, ["plat", "vegan"], Instructions: "Cuire doucement."));
            recipeResponse.EnsureSuccessStatusCode();
            var recipe = (await recipeResponse.Content.ReadFromJsonAsync<RecipeDto>())!;

            var ingredientResponse = await client.PostAsJsonAsync($"/api/food/recipes/{recipe.Id}/ingredients",
                new AddRecipeIngredientRequest(food.Id, 300, "g"));
            ingredientResponse.EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.NotFound,
                (await otherHousehold.GetAsync($"/api/food/recipes/{recipe.Id}")).StatusCode);

            var update = await client.PutAsJsonAsync($"/api/food/recipes/{recipe.Id}",
                new UpdateRecipeRequest(DurationMinutes: 40, Instructions: "Cuire doucement et servir."));
            update.EnsureSuccessStatusCode();
            var updated = (await update.Content.ReadFromJsonAsync<RecipeDto>())!;
            Assert.Equal(40, updated.DurationMinutes);
            Assert.Single(updated.Ingredients);
            Assert.Equal("Cuire doucement et servir.", updated.Instructions);
        }

        await using var restarted = new LifeOSApiFactory(postgres.ConnectionString);
        using var reader = restarted.CreateClient().AsUser(userA);
        var recipes = await reader.GetFromJsonAsync<List<RecipeDto>>("/api/food/recipes");
        var persisted = Assert.Single(recipes!);
        Assert.Equal("Dhal", persisted.Name);
        Assert.Equal(40, persisted.DurationMinutes);
        Assert.Equal("Cuire doucement et servir.", persisted.Instructions);
        Assert.Equal(300, Assert.Single(persisted.Ingredients).Quantity);
    }
}
