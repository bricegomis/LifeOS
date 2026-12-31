using LifeOS.Domain.Tasks;

namespace LifeOS.Domain.Tests.Tasks;

/// <summary>ADR 0034: a time on a todo or a household routine, and when its notification is due.</summary>
public sealed class TaskTimeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 9);

    [Fact]
    public void A_todo_time_needs_a_due_day_and_goes_with_it()
    {
        var todo = Todo.Create(Guid.NewGuid(), Guid.NewGuid(), "Appeler la banque", null, null, 15, null, null, Now);
        Assert.Throws<ArgumentException>(() => todo.SetTime(new TimeOnly(14, 0), 0, Now));

        todo.Update("Appeler la banque", null, Today, 15, null, null, Now);
        todo.SetTime(new TimeOnly(14, 0, 45), 15, Now);
        Assert.Equal((new TimeOnly(14, 0), 15), (todo.DueAt, todo.RemindMinutesBefore));
        Assert.Throws<ArgumentException>(() => todo.SetTime(new TimeOnly(14, 0), 30, Now));

        todo.Update("Appeler la banque", null, null, 15, null, null, Now);
        Assert.Equal((null, null), (todo.DueAt, todo.RemindMinutesBefore));
    }

    [Fact]
    public void Moving_a_todo_changes_its_day_and_time_and_nothing_else()
    {
        var todo = Todo.Create(Guid.NewGuid(), Guid.NewGuid(), "Laverie", "Prendre la lessive", Today, 75, "high", ["maison"], Now);
        todo.MoveTo(Today.AddDays(1), new TimeOnly(15, 0), null, Now);
        // A time it did not have notifies at the time; one it had keeps its choice.
        Assert.Equal((Today.AddDays(1), new TimeOnly(15, 0), 0, 75), (todo.DueOn, todo.DueAt, todo.RemindMinutesBefore, todo.DurationMinutes));
        todo.SetTime(todo.DueAt, null, Now);
        todo.MoveTo(Today, new TimeOnly(16, 15), 90, Now);
        Assert.Equal((Today, new TimeOnly(16, 15), (int?)null, 90), (todo.DueOn, todo.DueAt, todo.RemindMinutesBefore, todo.DurationMinutes));
        Assert.Equal(("Prendre la lessive", "high", "maison"), (todo.Notes, todo.Priority, todo.Tags.Single()));

        todo.MoveTo(Today, null, null, Now);
        Assert.Equal((null, null), (todo.DueAt, todo.RemindMinutesBefore));
        Assert.Throws<ArgumentException>(() => todo.MoveTo(Today, null, 0, Now));
        todo.Complete(Today, Today, Now);
        Assert.Throws<ArgumentException>(() => todo.MoveTo(Today, null, null, Now));
    }

    [Fact]
    public void No_time_means_no_notification()
    {
        Assert.Equal((null, null), TaskTime.Check(null, 15));
        Assert.Equal((new TimeOnly(9, 0), (int?)null), TaskTime.Check(new TimeOnly(9, 0), null));
    }
}
