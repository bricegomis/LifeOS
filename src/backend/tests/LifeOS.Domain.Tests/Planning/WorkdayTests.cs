using LifeOS.Domain.Planning;

namespace LifeOS.Domain.Tests.Planning;

/// <summary>ADR 0039: the status of a day for a profile.</summary>
public sealed class WorkdayTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 24);

    [Fact]
    public void A_workday_has_a_known_status_and_an_optional_note()
    {
        var workday = Workday.Create(Guid.NewGuid(), Guid.NewGuid(), Day, " Remote ", "  ", Now);
        Assert.Equal((Workday.Remote, (string?)null, Day), (workday.Status, workday.Note, workday.Date));

        workday.Set("off", " Noël ", Now.AddHours(1));
        Assert.Equal((Workday.Off, "Noël", Now.AddHours(1)), (workday.Status, workday.Note, workday.UpdatedAt));
    }

    [Theory]
    [InlineData("")]
    [InlineData("teletravail")]
    [InlineData("holiday")]
    public void An_unknown_status_is_refused(string status) =>
        Assert.Throws<ArgumentException>(() => Workday.Create(Guid.NewGuid(), Guid.NewGuid(), Day, status, null, Now));

    [Fact]
    public void A_workday_needs_a_household_a_profile_and_a_short_note()
    {
        Assert.Throws<ArgumentException>(() => Workday.Create(Guid.Empty, Guid.NewGuid(), Day, "office", null, Now));
        Assert.Throws<ArgumentException>(() => Workday.Create(Guid.NewGuid(), Guid.Empty, Day, "office", null, Now));
        Assert.Throws<ArgumentException>(() => Workday.Create(Guid.NewGuid(), Guid.NewGuid(), Day, "office", new string('x', 201), Now));
    }
}
