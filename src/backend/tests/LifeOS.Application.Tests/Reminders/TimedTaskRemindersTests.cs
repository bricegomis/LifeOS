using LifeOS.Application.Reminders;

namespace LifeOS.Application.Tests.Reminders;

/// <summary>ADR 0034: tasks with a time notify at their time minus their lead, once per time and lead.</summary>
public sealed class TimedTaskRemindersTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private static readonly Guid Bank = Guid.NewGuid();
    private static readonly Guid Bins = Guid.NewGuid();

    private static readonly TimedTask[] Tasks =
    [
        new("todo", Bank, "Appeler la banque", new TimeOnly(14, 0), 15, 15),
        new("routine", Bins, "Sortir les poubelles", new TimeOnly(19, 0), 0, null),
    ];

    [Fact]
    public void A_task_is_due_from_its_time_minus_its_lead_for_45_minutes()
    {
        Assert.Empty(TimedTaskReminders.Due(Tasks, Today, new TimeOnly(13, 44)));
        var due = Assert.Single(TimedTaskReminders.Due(Tasks, Today, new TimeOnly(13, 45)));
        Assert.Equal($"todo:{Bank}:2026-12-09:14:00:15", due.Key);
        Assert.Equal(new ReminderMessage("Appeler la banque", "À 14:00, dans 15 min · 15 min", $"#/tasks/todo/{Bank}"), due.Message);
        Assert.Single(TimedTaskReminders.Due(Tasks, Today, new TimeOnly(14, 29)));
        Assert.Empty(TimedTaskReminders.Due(Tasks, Today, new TimeOnly(14, 30)));

        var routine = Assert.Single(TimedTaskReminders.Due(Tasks, Today, new TimeOnly(19, 0)));
        Assert.Equal(new ReminderMessage("Sortir les poubelles", "À 19:00", $"#/tasks/routine/{Bins}"), routine.Message);
    }

    [Fact]
    public void A_planned_sport_session_opens_the_planner()
    {
        var session = new TimedTask("session", Guid.NewGuid(), "Footing", new TimeOnly(18, 30), 60, 45);
        var due = Assert.Single(TimedTaskReminders.Due([session], Today, new TimeOnly(17, 30)));
        Assert.Equal($"session:{session.Id}:2026-12-09:18:30:60", due.Key);
        Assert.Equal(new ReminderMessage("Footing", "À 18:30, dans 1 h · 45 min", "#/planning"), due.Message);
    }

    [Fact]
    public void The_lead_never_goes_before_midnight() =>
        Assert.Equal(new TimeOnly(0, 0), TimedTaskReminders.NotifyAt(new TimeOnly(0, 30), 60));

    [Fact]
    public void A_new_time_or_lead_is_a_new_key()
    {
        var before = TimedTaskReminders.Due([Tasks[0]], Today, new TimeOnly(13, 50))[0].Key;
        var later = TimedTaskReminders.Due([Tasks[0] with { At = new TimeOnly(14, 5) }], Today, new TimeOnly(13, 50))[0].Key;
        Assert.NotEqual(before, later);
        Assert.Equal("À 09:00, dans 1 h · 1 h 30",
            TimedTaskReminders.Message(new TimedTask("todo", Bank, "Rendez-vous", new TimeOnly(9, 0), 60, 90)).Body);
    }
}
