using LifeOS.Domain.Planning;

namespace LifeOS.Domain.Tests.Planning;

public sealed class PlannedMealTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 13);

    [Theory]
    [InlineData(6, 0, "breakfast")]
    [InlineData(10, 15, "breakfast")]
    [InlineData(10, 30, "lunch")]
    [InlineData(15, 45, "lunch")]
    [InlineData(16, 0, "dinner")]
    [InlineData(20, 45, "dinner")]
    public void The_time_decides_the_moment(int hour, int minute, string moment) =>
        Assert.Equal(moment, MealMoments.At(new TimeOnly(hour, minute)));

    [Theory]
    [InlineData(5, 45, 60)]
    [InlineData(20, 30, 60)]
    [InlineData(12, 10, 60)]
    [InlineData(12, 0, 10)]
    [InlineData(12, 0, 50)]
    public void A_meal_stays_between_6_and_21_by_steps_of_15_minutes(int hour, int minute, int duration) =>
        Assert.Throws<ArgumentException>(() => PlannedMeal.Plan(Guid.NewGuid(), Today, new TimeOnly(hour, minute), duration, Now));

    [Fact]
    public void A_proposed_meal_waits_then_expires_when_its_day_has_passed()
    {
        var meal = PlannedMeal.Propose(Guid.NewGuid(), Guid.NewGuid(), Today, new TimeOnly(20, 0), 60, Today, Now);
        Assert.Equal(("pending", "dinner", new TimeOnly(21, 0)), (meal.StateOn(Today), meal.Moment, meal.End));
        Assert.Equal("expired", meal.StateOn(Today.AddDays(1)));
        Assert.Throws<ArgumentException>(() => meal.Accept(Today.AddDays(1), Now));
        Assert.Throws<ArgumentException>(() => PlannedMeal.Propose(Guid.NewGuid(), Guid.NewGuid(), Today.AddDays(-1), new TimeOnly(8, 0), 60, Today, Now));
    }

    [Fact]
    public void Only_a_meal_of_the_plan_up_to_today_is_noted_not_eaten()
    {
        var meal = PlannedMeal.Plan(Guid.NewGuid(), Today, new TimeOnly(12, 30), 60, Now);
        meal.MarkSkipped(true, Today, Now);
        Assert.True(meal.Skipped);
        meal.MarkSkipped(false, Today, Now);
        Assert.False(meal.Skipped);
        Assert.Throws<ArgumentException>(() => meal.MarkSkipped(true, Today.AddDays(-1), Now));
        var proposed = PlannedMeal.Propose(Guid.NewGuid(), Guid.NewGuid(), Today, new TimeOnly(19, 0), 60, Today, Now);
        Assert.Throws<ArgumentException>(() => proposed.MarkSkipped(true, Today, Now));

        // Another time of the same day keeps the note, another day forgets it, and « Rien à prévoir » has none.
        meal.MarkSkipped(true, Today, Now);
        meal.Move(Today, new TimeOnly(13, 0), 60, Now);
        Assert.True(meal.Skipped);
        meal.Move(Today.AddDays(1), new TimeOnly(13, 0), 60, Now);
        Assert.False(meal.Skipped);
        meal.Move(Today, new TimeOnly(13, 0), 60, Now);
        meal.MarkSkipped(true, Today, Now);
        meal.MarkNothing(null, Now);
        Assert.False(meal.Skipped);
        Assert.Throws<ArgumentException>(() => meal.MarkSkipped(true, Today, Now));
    }

    [Fact]
    public void A_refused_meal_keeps_its_reason_and_is_no_longer_editable()
    {
        var meal = PlannedMeal.Propose(Guid.NewGuid(), Guid.NewGuid(), Today, new TimeOnly(12, 30), 60, Today, Now);
        meal.Refuse("  pas de poisson  ", Today, Now);
        Assert.Equal(("refused", "pas de poisson", false), (meal.StateOn(Today), meal.RefuseReason, meal.IsInPlan));
        Assert.Throws<ArgumentException>(() => meal.CheckEditable(Today));
        Assert.Throws<ArgumentException>(() => meal.Refuse(null, Today, Now));
    }

    [Fact]
    public void Nothing_to_plan_drops_the_content()
    {
        var meal = PlannedMeal.Plan(Guid.NewGuid(), Today, MealMoments.DefaultStart("lunch"), 60, Now);
        meal.SetContent(Guid.NewGuid(), Now);
        meal.MarkNothing("au restaurant", Now);
        Assert.Equal((true, (Guid?)null, "au restaurant", "planned"), (meal.Nothing, meal.ContentId, meal.NothingNote, meal.StateOn(Today)));
    }
}
