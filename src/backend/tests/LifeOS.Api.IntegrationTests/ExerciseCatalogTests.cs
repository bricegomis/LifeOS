using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;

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
        Assert.All(data.All, e => Assert.All(Enumerable.Range(0, e.Photos), i => Assert.NotNull(data.PhotoFile(CatalogExercise.PhotoPath(e.Id, i)))));
        Assert.Null(data.PhotoFile(CatalogExercise.PhotoPath("External_Rotation_with_Band", 2)));
        Assert.Null(data.PhotoFile("catalog/../exercises.json"));
        Assert.Null(data.PhotoFile("External_Rotation_with_Band_0.jpg"));
    }
}

/// <summary>
/// ADR 0028: the catalogue's exercises are shared rows, the same for every household, read-only, used directly by
/// routines and logs; a household lists its own exercises and the shared ones it uses.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class ExerciseCatalogTests(PostgresContainerFixture postgres)
{
    private static readonly Guid Band = CatalogExercise.ExerciseIdOf("External_Rotation_with_Band");

    [Fact]
    public async Task A_favorite_exercise_is_kept_per_household_shared_ones_included()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var created = await client.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Chaise", null, "hold"));
        var own = (await created.Content.ReadFromJsonAsync<ExerciseDto>())!;

        foreach (var id in new[] { Band, own.Id, own.Id })
            Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/sport/exercises/{id}/favorite", null)).StatusCode);
        var all = (await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises?all=true"))!;
        Assert.Equal(new[] { Band, own.Id }.Order(), all.Where(e => e.Favorite).Select(e => e.Id).Order());
        Assert.True((await client.GetFromJsonAsync<ExerciseDto>($"/api/sport/exercises/{Band}"))!.Favorite);

        Assert.False((await other.GetFromJsonAsync<ExerciseDto>($"/api/sport/exercises/{Band}"))!.Favorite);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsync($"/api/sport/exercises/{own.Id}/favorite", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/sport/exercises/{Band}/favorite")).StatusCode);
        Assert.False((await client.GetFromJsonAsync<ExerciseDto>($"/api/sport/exercises/{Band}"))!.Favorite);
    }

    [Fact]
    public async Task A_shared_exercise_is_seen_by_every_household_used_directly_and_never_changed()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());

        var all = (await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises?all=true"))!;
        Assert.Equal(876, all.Count(e => e.Shared));
        Assert.Empty((await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!);
        var band = (await client.GetFromJsonAsync<ExerciseDto>($"/api/sport/exercises/{Band}"))!;
        Assert.Equal(("External_Rotation_with_Band", true, true), (band.CatalogId, band.Shared, band.MeasureLocked));
        Assert.Contains("deltoid-rear", band.PrimaryMuscles);
        Assert.Equal(["Départ", "Arrivée"], band.Photos.Select(p => p.Caption));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/sport/exercises/{Band}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync($"/api/sport/exercises/{Band}/photos/{band.Photos[1].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/sport/exercise-catalog")).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/sport/exercises/{Band}",
            new ExerciseRequest("Renommé", null, band.Measure))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"/api/sport/exercises/{Band}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"/api/sport/exercises/{Band}/photos/{band.Photos[0].Id}")).StatusCode);

        var routine = await client.PostAsJsonAsync("/api/sport/routines",
            new RoutineRequest(null, "Épaules", [1, 2, 3, 4, 5, 6, 7], 1, [new RoutineLineRequest(Band, 3, 15, null)]));
        Assert.True(routine.IsSuccessStatusCode, await routine.Content.ReadAsStringAsync());
        var report = (await routine.Content.ReadFromJsonAsync<RoutineReportDto>())!;
        Assert.Equal(band.Name, report.Routine.Lines.Single().ExerciseName);
        var log = await client.PostAsJsonAsync($"/api/sport/exercises/{Band}/logs", new ExerciseLogRequest(2, 12));
        Assert.True(log.IsSuccessStatusCode, await log.Content.ReadAsStringAsync());

        Assert.Equal([Band], (await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!.Select(e => e.Id));
        Assert.Empty((await other.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!);
        Assert.Empty((await other.GetFromJsonAsync<List<ExerciseWeekSetsDto>>("/api/sport/exercises/week"))!);
        Assert.Equal(band.Name, (await other.GetFromJsonAsync<ExerciseDto>($"/api/sport/exercises/{Band}"))!.Name);
    }

    [Fact]
    public async Task An_own_exercise_stays_in_its_household_and_may_name_a_shared_one_as_variant()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var created = await client.PostAsJsonAsync("/api/sport/exercises",
            new ExerciseRequest("Rotation externe isométrique", null, "hold", HarderExerciseId: Band, PrimaryMuscles: ["deltoid-rear"]));
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var own = (await created.Content.ReadFromJsonAsync<ExerciseDto>())!;
        Assert.Equal((false, Band), (own.Shared, own.HarderExerciseId));

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/sport/exercises/{own.Id}")).StatusCode);
        Assert.DoesNotContain((await other.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises?all=true"))!, e => e.Id == own.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/sport/routines",
            new RoutineRequest(null, "x", [1], 0, [new RoutineLineRequest(own.Id, 1, 10, null)]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/sport/exercises",
            new ExerciseRequest("Copie", null, "hold", EasierExerciseId: own.Id))).StatusCode);
    }
}
