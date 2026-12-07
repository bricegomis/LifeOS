using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Products;
using LifeOS.Api.Food.Receipts;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Food.Reviews;
using LifeOS.Api.Households;
using LifeOS.Api.Sports;

namespace LifeOS.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class HouseholdReviewsTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Post<T>(HttpClient client, string path, object request)
    {
        var response = await client.PostAsJsonAsync(path, request);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task Reviews_allow_zero_per_profile_on_foods_and_recipes_and_reject_removed_groups()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var otherHousehold = factory.CreateClient().AsUser(Guid.NewGuid());
        var profileId = (await Post<JsonElement>(client, "/api/households/profiles/",
            new { displayName = "Enfant", portionCoefficient = 0.5m })).GetProperty("id").GetGuid();
        var otherProfileId = (await Post<JsonElement>(client, "/api/households/profiles/",
            new { displayName = "Parent", portionCoefficient = 1m })).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/household-groups/")).StatusCode);
        var food = await Post<FoodItemDto>(client, "/api/food/foods",
            new { name = "Mozzarella", family = "other", referenceUnit = "1 pièce", nutrition = (object?)null });

        await Post<ReviewDto>(client, $"/api/food/foods/{food.Id}/reviews",
            new { memberProfileId = profileId, score = 0, comment = (string?)null });
        await Post<ReviewDto>(client, $"/api/food/foods/{food.Id}/reviews",
            new { memberProfileId = otherProfileId, score = (int?)null, comment = "Appréciée" });
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/food/foods/{food.Id}/reviews",
            new { memberProfileId = profileId, score = 5, comment = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/food/foods/{food.Id}/reviews",
            new { memberProfileId = Guid.NewGuid(), score = 5, comment = (string?)null })).StatusCode);
        var foodReviews = await client.GetFromJsonAsync<List<ReviewDto>>($"/api/food/foods/{food.Id}/reviews");
        Assert.Equal(2, foodReviews!.Count);
        Assert.Contains(foodReviews, review => review.Score == 0 && review.MemberProfileId == profileId);
        Assert.Contains(foodReviews, review => review.Comment == "Appréciée" && review.MemberProfileId == otherProfileId && review.ProfileName == "Parent");
        Assert.Equal(HttpStatusCode.NotFound, (await otherHousehold.GetAsync($"/api/food/foods/{food.Id}/reviews")).StatusCode);

        var recipe = await Post<RecipeDto>(client, "/api/food/recipes",
            new { name = "Salade", servings = 2, durationMinutes = 0 });
        await Post<ReviewDto>(client, $"/api/food/recipes/{recipe.Id}/reviews",
            new { memberProfileId = profileId, score = 8, comment = (string?)null });
        var recipeReviews = await client.GetFromJsonAsync<List<ReviewDto>>($"/api/food/recipes/{recipe.Id}/reviews");
        Assert.Equal(8, Assert.Single(recipeReviews!).Score);
        Assert.Equal(HttpStatusCode.NotFound, (await otherHousehold.GetAsync($"/api/food/recipes/{recipe.Id}/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/households/profiles/{profileId}")).StatusCode);
    }
}
