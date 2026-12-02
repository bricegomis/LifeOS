using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports.Contracts;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0028: the shared catalogue shipped with the API is valid against the fixed lists and has its photos.</summary>
public sealed class ExerciseCatalogFileTests
{
    [Fact]
    public void Every_catalogue_exercise_is_valid_and_has_its_photos()
    {
        var data = new ExerciseCatalogData();
        Assert.Equal(876, data.All.Count);
        Assert.Empty(data.All.SelectMany(e => e.Problems()));
        Assert.Equal(data.All.Count, data.All.Select(e => e.Name).Distinct().Count());
        Assert.All(data.All, e => Assert.All(Enumerable.Range(0, e.Photos), i => Assert.NotNull(data.PhotoPath(e.Id, i))));
        Assert.Null(data.PhotoPath("External_Rotation_with_Band", 2));
        Assert.Null(data.PhotoPath("../exercises.json", 0));
    }
}

/// <summary>ADR 0028: a household reads the catalogue and copies an exercise, with its photos, into its own library.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ExerciseCatalogTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task A_catalogue_exercise_is_copied_once_with_its_photos_and_only_for_its_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());

        var list = (await client.GetFromJsonAsync<List<CatalogExerciseSummaryDto>>("/api/sport/exercise-catalog"))!;
        Assert.Equal(876, list.Count);
        var band = (await client.GetFromJsonAsync<CatalogExerciseDto>("/api/sport/exercise-catalog/External_Rotation_with_Band"))!;
        Assert.Contains("deltoid-rear", band.PrimaryMuscles);
        Assert.Null(band.LibraryExerciseId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/sport/exercise-catalog/External_Rotation_with_Band/photos/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/sport/exercise-catalog/External_Rotation_with_Band/photos/2")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/sport/exercise-catalog/Nope")).StatusCode);

        var copied = await client.PostAsync("/api/sport/exercise-catalog/External_Rotation_with_Band/copy", null);
        Assert.True(copied.IsSuccessStatusCode, await copied.Content.ReadAsStringAsync());
        var exercise = (await copied.Content.ReadFromJsonAsync<ExerciseDto>())!;
        Assert.Equal(("External_Rotation_with_Band", band.Name, 2), (exercise.CatalogId, exercise.Name, exercise.Photos.Count));
        Assert.Equal(["Départ", "Arrivée"], exercise.Photos.Select(p => p.Caption));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/sport/exercises/{exercise.Id}/image")).StatusCode);

        var again = (await (await client.PostAsync("/api/sport/exercise-catalog/External_Rotation_with_Band/copy", null)).Content.ReadFromJsonAsync<ExerciseDto>())!;
        Assert.Equal(exercise.Id, again.Id);
        Assert.Single((await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!);
        Assert.Equal(exercise.Id, (await client.GetFromJsonAsync<CatalogExerciseDto>("/api/sport/exercise-catalog/External_Rotation_with_Band"))!.LibraryExerciseId);

        Assert.Null((await other.GetFromJsonAsync<CatalogExerciseDto>("/api/sport/exercise-catalog/External_Rotation_with_Band"))!.LibraryExerciseId);
        Assert.Empty((await other.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!);
    }
}
