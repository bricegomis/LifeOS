using LifeOS.Application.Reminders;

namespace LifeOS.Application.Tests.Reminders;

public sealed class RoutineNudgesTests
{
    private static readonly TimeOnly[] Three = [new(12, 0), new(15, 0), new(18, 0)];

    private static ReminderMessage? At(int hour, params RoutineProgress[] routines) => RoutineNudges.Compose(routines, Three, new TimeOnly(hour, 0));

    [Theory]
    [InlineData(12, 1, true)]
    [InlineData(12, 2, false)]
    [InlineData(15, 2, true)]
    [InlineData(15, 3, false)]
    [InlineData(18, 4, true)]
    [InlineData(18, 5, false)]
    public void Six_sets_are_expected_little_by_little(int hour, int done, bool nudged) =>
        Assert.Equal(nudged, At(hour, new RoutineProgress("Squat profond", null, done, 6)) is not null);

    [Fact]
    public void One_message_lists_the_routines_behind()
    {
        var message = At(12, new("Squat profond", null, 0, 6), new("Boulot", "matin", 1, 5), new("Gainage", null, 1, 2));
        Assert.Equal(("Routines à avancer", "Squat profond : 0 sur 6 séries\nBoulot : 1 sur 5 séries", "#/today"),
            (message!.Title, message.Body, message.Url));
    }

    [Fact]
    public void A_routine_is_not_late_before_its_moment()
    {
        Assert.Null(At(12, new RoutineProgress("Étirements", "midi", 0, 1)));
        Assert.NotNull(At(15, new RoutineProgress("Étirements", "midi", 0, 1)));
        Assert.Null(At(15, new RoutineProgress("Mobilité", "soir", 0, 1)));
        Assert.NotNull(At(18, new RoutineProgress("Mobilité", "soir", 0, 1)));
    }

    [Fact]
    public void The_latest_chosen_time_that_has_come_is_due()
    {
        TimeOnly[] times = [new(12, 0), new(12, 30)];
        Assert.Null(RoutineNudges.DueAt(times, new TimeOnly(11, 59)));
        Assert.Equal(new TimeOnly(12, 0), RoutineNudges.DueAt(times, new TimeOnly(12, 29)));
        Assert.Equal(new TimeOnly(12, 30), RoutineNudges.DueAt(times, new TimeOnly(12, 35)));
        Assert.Null(RoutineNudges.DueAt(times, new TimeOnly(13, 15)));
        Assert.Null(RoutineNudges.DueAt([], new TimeOnly(12, 0)));
    }
}
