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
    public void No_time_means_no_notification()
    {
        Assert.Equal((null, null), TaskTime.Check(null, 15));
        Assert.Equal((new TimeOnly(9, 0), (int?)null), TaskTime.Check(new TimeOnly(9, 0), null));
    }
}
