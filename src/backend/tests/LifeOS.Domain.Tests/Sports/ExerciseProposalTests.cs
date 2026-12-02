using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

/// <summary>ADR 0028: a proposal targets a new routine or an existing one, with library or catalogue exercises.</summary>
public sealed class ExerciseProposalTests
{
    private static readonly Guid Household = Guid.NewGuid(), Profile = Guid.NewGuid();

    private static ExerciseProposal Create(Guid? routineId, string? routineName, int days, params ExerciseProposalLineInput[] lines) =>
        ExerciseProposal.Create(Household, Profile, "Titre", "Raison", null, routineId, routineName, days, null, lines, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Lines_keep_their_order_and_each_comes_from_the_library_or_the_catalogue()
    {
        var exercise = Guid.NewGuid();
        var proposal = Create(null, "Récup", 127, new ExerciseProposalLineInput(null, "Plank", 2, 30, null, null), new ExerciseProposalLineInput(exercise, null, 3, 10, 0, "Pourquoi"));
        Assert.Equal(["Plank", null], proposal.OrderedLines.Select(l => l.CatalogId));
        Assert.Null(proposal.OrderedLines.Last().LoadKg);
        Assert.All(proposal.Lines, l => Assert.Equal(Household, l.HouseholdId));

        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 127, new ExerciseProposalLineInput(exercise, "Plank", 1, 10, null, null)));
        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 127, new ExerciseProposalLineInput(null, null, 1, 10, null, null)));
        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 127, new ExerciseProposalLineInput(exercise, null, 1, 10, null, null), new ExerciseProposalLineInput(exercise, null, 2, 10, null, null)));
        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 127, new ExerciseProposalLineInput(exercise, null, 0, 10, null, null)));
        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 127));
    }

    [Fact]
    public void A_proposal_creates_a_routine_or_completes_one_never_both()
    {
        var line = new ExerciseProposalLineInput(null, "Plank", 1, 30, null, null);
        Assert.Equal("Récup", Create(null, "Récup", 1, line).RoutineName);
        Assert.Null(Create(Guid.NewGuid(), null, 0, line).RoutineName);
        Assert.Throws<ArgumentException>(() => Create(Guid.NewGuid(), "Récup", 0, line));
        Assert.Throws<ArgumentException>(() => Create(null, null, 1, line));
        Assert.Throws<ArgumentException>(() => Create(null, "Récup", 0, line));
    }
}
