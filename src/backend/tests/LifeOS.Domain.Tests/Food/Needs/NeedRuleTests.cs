using LifeOS.Domain.Food.Needs;

namespace LifeOS.Domain.Tests.Food.Needs;

public sealed class NeedRuleTests
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Profile = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 6);

    private static NeedRule Legumes() =>
        NeedRule.Create(Household, Profile, " Légumineuses ", "reintroduce", null, "Lentilles corail, 40 g crues", Day);

    [Fact]
    public void A_need_has_a_known_level_and_a_reintroduction_needs_a_step()
    {
        var gluten = NeedRule.Create(Household, Profile, "Gluten", "AVOID", " ", null, Day);
        Assert.Equal(("Gluten", "avoid", null, null), (gluten.Subject, gluten.Level, gluten.Detail, gluten.Step));
        Assert.Throws<ArgumentException>(() => NeedRule.Create(Household, Profile, "Gluten", "favor", null, null, Day));
        Assert.Throws<ArgumentException>(() => NeedRule.Create(Household, Profile, " ", "avoid", null, null, Day));
        Assert.Throws<ArgumentException>(() => NeedRule.Create(Household, Profile, "FODMAP", "reintroduce", null, null, Day));
        Assert.Throws<ArgumentException>(() => NeedRule.Create(Household, Guid.Empty, "Gluten", "avoid", null, null, Day));

        var legumes = Legumes();
        Assert.Equal(("Légumineuses", "Lentilles corail, 40 g crues", Day), (legumes.Subject, legumes.Step, legumes.StepSince));
    }

    [Fact]
    public void Updating_keeps_the_current_step_which_only_changes_through_the_journal()
    {
        var legumes = Legumes();
        legumes.Update("Légumineuses", "reintroduce", "Bien cuites", "Autre palier", Day.AddDays(3));
        Assert.Equal("Lentilles corail, 40 g crues", legumes.Step);
        Assert.Empty(legumes.Entries);

        legumes.Update("Légumineuses", "limit", null, null, Day);
        Assert.Throws<ArgumentException>(() => legumes.ChangeStep("60 g", Day));
        Assert.Throws<ArgumentException>(() => legumes.AddTrial(Day, null, "dhal", null, "good", null));

        var gluten = NeedRule.Create(Household, Profile, "Gluten", "avoid", null, null, Day);
        Assert.Throws<ArgumentException>(() => gluten.Update("Gluten", "reintroduce", null, null, Day));
        gluten.Update("Gluten", "reintroduce", null, "Un peu de pain au levain", Day);
        Assert.Equal(("Un peu de pain au levain", Day), (gluten.Step, gluten.StepSince));
    }

    [Fact]
    public void A_step_change_is_written_in_the_journal_and_starts_a_new_trial_count()
    {
        var legumes = Legumes();
        var lentils = Guid.NewGuid();
        legumes.AddTrial(Day.AddDays(1), lentils, "dhal", "40 g crues", "good", null);
        legumes.AddTrial(Day.AddDays(2), null, "houmous", "1 c. à soupe", "MILD", "ballonnements");
        Assert.Equal(2, legumes.TrialsOfCurrentStep().Count());

        Assert.Throws<ArgumentException>(() => legumes.ChangeStep("Lentilles corail, 40 g crues", Day));
        var change = legumes.ChangeStep("Lentilles corail, 60 g crues", Day.AddDays(4));
        Assert.Equal(("step", "Lentilles corail, 40 g crues", "Lentilles corail, 60 g crues"), (change.Kind, change.FromStep, change.ToStep));
        Assert.Equal(Day.AddDays(4), legumes.StepSince);
        Assert.Empty(legumes.TrialsOfCurrentStep());

        var sameDay = legumes.AddTrial(Day.AddDays(4), lentils, null, "60 g", "good", null);
        Assert.Equal([sameDay.Id, change.Id], legumes.Journal().Take(2).Select(e => e.Id));
        Assert.Single(legumes.TrialsOfCurrentStep());
    }

    [Fact]
    public void A_trial_names_a_food_or_a_dish_and_has_a_known_verdict()
    {
        var legumes = Legumes();
        Assert.Throws<ArgumentException>(() => legumes.AddTrial(Day, null, " ", null, "good", null));
        Assert.Throws<ArgumentException>(() => legumes.AddTrial(Day, Guid.Empty, null, null, "good", null));
        Assert.Throws<ArgumentException>(() => legumes.AddTrial(Day, Guid.NewGuid(), null, null, "ok", null));

        var trial = legumes.AddTrial(Day, Guid.NewGuid(), null, null, "bad", null);
        legumes.UpdateTrial(trial.Id, Day, Guid.Empty, "soupe", "30 g", "mild", "un peu");
        Assert.Equal((null, "soupe", "mild"), (trial.FoodItemId, trial.What, trial.Verdict));

        var step = legumes.ChangeStep("50 g", Day);
        Assert.Throws<ArgumentException>(() => legumes.UpdateTrial(step.Id, Day, null, "x", null, "good", null));
        legumes.RemoveEntry(step.Id);
        Assert.Throws<ArgumentException>(() => legumes.RemoveEntry(step.Id));
        Assert.Single(legumes.Entries);
    }

    [Fact]
    public void Kitchen_equipment_and_notes_are_trimmed_and_required()
    {
        var oven = KitchenEquipment.Create(Household, " Four à gaz ", true, "chauffe par le bas");
        Assert.Equal(("Four à gaz", true), (oven.Name, oven.Has));
        Assert.Throws<ArgumentException>(() => KitchenEquipment.Create(Household, "", false, null));
        Assert.Throws<ArgumentException>(() => FoodNeedsNote.Create(Household, null, " "));
        Assert.Null(FoodNeedsNote.Create(Household, null, "Batch le dimanche").MemberProfileId);
    }
}
