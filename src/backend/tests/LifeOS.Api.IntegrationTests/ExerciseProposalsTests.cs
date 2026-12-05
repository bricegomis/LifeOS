using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Sports;
using LifeOS.Application.Sports.Contracts;
using LifeOS.Domain.Sports;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0028: Claude's proposals change nothing until accepted; accepting creates or completes a routine.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ExerciseProposalsTests(PostgresContainerFixture postgres)
{
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task A_new_routine_proposal_uses_shared_exercises_once_accepted()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var proposal = await Read<ExerciseProposalDto>(await client.PostAsJsonAsync("/api/sport/proposals", new ExerciseProposalRequest(
            "Récup course", "3 sorties cette semaine.",
            [new ExerciseProposalLineRequest(CatalogExercise.ExerciseIdOf("Calf_Stretch_Hands_Against_Wall"), 2, 45, null, "Mollets"),
             new ExerciseProposalLineRequest(CatalogExercise.ExerciseIdOf("Kneeling_Hip_Flexor"), 2, 45, null, "Fléchisseurs")],
            RoutineName: "Récup course", Days: [2, 4, 6], Moment: "soir")));
        Assert.Equal(["Étirement du mollet, mains au mur", "Étirement des fléchisseurs de hanche à genoux"], proposal.Lines.Select(l => l.Name));
        Assert.Equal(2, (await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!.Count(e => e.Shared));
        Assert.Empty((await other.GetFromJsonAsync<List<ExerciseProposalDto>>("/api/sport/proposals"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/sport/proposals/{proposal.Id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/sport/proposals/{proposal.Id}")).StatusCode);

        var report = await Read<RoutineReportDto>(await client.PostAsync($"/api/sport/proposals/{proposal.Id}/accept", null));
        Assert.Equal(("Récup course", "soir"), (report.Routine.Name, report.Routine.Moment));
        Assert.Equal([2, 4, 6], report.Routine.Days);
        Assert.Equal([45, 45], report.Routine.Lines.Select(l => l.Target));
        var exercises = (await client.GetFromJsonAsync<List<ExerciseDto>>("/api/sport/exercises"))!;
        Assert.Equal(2, exercises.Count);
        Assert.All(exercises, e => Assert.True(e.Shared));
        Assert.Empty((await client.GetFromJsonAsync<List<ExerciseProposalDto>>("/api/sport/proposals"))!);
    }

    [Fact]
    public async Task An_addition_completes_the_routine_and_a_refusal_changes_nothing()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var plank = await Read<ExerciseDto>(await client.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Planche", null, "hold")));
        var iso = await Read<ExerciseDto>(await client.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Rotation externe isométrique", null, "hold")));
        var routine = (await Read<RoutineReportDto>(await client.PostAsJsonAsync("/api/sport/routines",
            new RoutineRequest(null, "Dos et épaules", [1, 3, 5], 1, [new RoutineLineRequest(plank.Id, 3, 30, null)])))).Routine;

        var foreign = await Read<ExerciseDto>(await other.PostAsJsonAsync("/api/sport/exercises", new ExerciseRequest("Pompes", null, "reps")));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/sport/proposals", new ExerciseProposalRequest("x", "y",
            [new ExerciseProposalLineRequest(foreign.Id, 1, 10)], routine.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/sport/proposals", new ExerciseProposalRequest("x", "y",
            [new ExerciseProposalLineRequest(foreign.Id, 1, 10)], routine.Id))).StatusCode);

        var refused = await Read<ExerciseProposalDto>(await client.PostAsJsonAsync("/api/sport/proposals", new ExerciseProposalRequest(
            "Épaule droite", "Douleur notée 4 fois.", [new ExerciseProposalLineRequest(iso.Id, 5, 45, null, "Calmer")], routine.Id,
            Warning: "Ce n'est pas un avis médical.")));
        Assert.Equal("Dos et épaules", refused.RoutineName);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/sport/proposals/{refused.Id}")).StatusCode);
        Assert.Single((await client.GetFromJsonAsync<List<RoutineReportDto>>("/api/sport/routines"))!.Single().Routine.Lines);

        var added = await Read<ExerciseProposalDto>(await client.PostAsJsonAsync("/api/sport/proposals", new ExerciseProposalRequest(
            "Épaule droite", "Douleur notée 4 fois.",
            [new ExerciseProposalLineRequest(iso.Id, 5, 45), new ExerciseProposalLineRequest(plank.Id, 2, 60)], routine.Id)));
        var report = await Read<RoutineReportDto>(await client.PostAsync($"/api/sport/proposals/{added.Id}/accept", null));
        Assert.Equal([plank.Id, iso.Id], report.Routine.Lines.Select(l => l.ExerciseId));
        Assert.Equal([1, 3, 5], report.Routine.Days);
        Assert.Equal(30, report.Routine.Lines[0].Target);
    }
}
