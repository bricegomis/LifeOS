using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

/// <summary>Photos, loads and results, « Suites de la séance » of a done session (ADR 0036).</summary>
public sealed class SessionFollowUpTests
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Profile = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 10);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 17, 0, 0, TimeSpan.Zero);

    private static SportSession Wod() => SportSession.Create(Household, Profile,
        new SportSessionValues(Today, Start, Start.AddMinutes(50), "crossfit", null, 50, null, null, 8, null, null, null, "WOD"), Today, Now);

    [Fact]
    public void Loads_are_replaced_in_order_and_everything_but_the_exercise_is_optional()
    {
        var session = Wod();
        var squat = Guid.NewGuid();
        var burpee = Guid.NewGuid();
        session.SetLoads([new(squat, 40.004m, 5, 8, " lourd "), new(burpee, null, 3, 15, null), new(squat, null, null, null, null)], Now);
        Assert.Equal([squat, burpee, squat], session.OrderedLoads.Select(l => l.ExerciseId));
        Assert.Equal(40m, session.OrderedLoads.First().LoadKg);
        Assert.Equal("lourd", session.OrderedLoads.First().Note);
        session.SetLoads([new(burpee, null, null, 20, null)], Now);
        Assert.Equal(20, Assert.Single(session.Loads).Reps);
        session.SetLoads([], Now);
        Assert.Empty(session.Loads);
    }

    [Fact]
    public void A_load_line_needs_an_exercise_and_sane_values()
    {
        var session = Wod();
        Assert.Throws<ArgumentException>(() => session.SetLoads([new(Guid.Empty, 20, 3, 10, null)], Now));
        Assert.Throws<ArgumentException>(() => session.SetLoads([new(Guid.NewGuid(), -1, 3, 10, null)], Now));
        Assert.Throws<ArgumentException>(() => session.SetLoads([new(Guid.NewGuid(), 20, 0, 10, null)], Now));
        Assert.Throws<ArgumentException>(() => session.SetLoads([new(Guid.NewGuid(), 20, 3, 0, null)], Now));
        Assert.Throws<ArgumentException>(() => session.SetLoads(
            Enumerable.Range(0, SportSessionLoad.MaxLines + 1).Select(_ => new SessionLoadValues(Guid.NewGuid(), null, null, null, null)).ToList(), Now));
    }

    [Fact]
    public void One_aftermath_sheet_per_session_with_known_zones()
    {
        var session = Wod();
        session.SetAftermath(new(["glutes", "quadriceps", "glutes"], 8, 3, true, " escaliers "), Now);
        var sheet = session.Aftermath!;
        Assert.Equal(["glutes", "quadriceps"], sheet.Zones);
        Assert.Equal("escaliers", sheet.Note);
        Assert.Equal([Today.AddDays(1), Today.AddDays(2), Today.AddDays(3)], sheet.DaysAfter(session.Date));
        session.SetAftermath(new(["calves"], 3, 1, false, null), Now);
        Assert.Equal(["calves"], session.Aftermath!.Zones);
        Assert.True(session.ClearAftermath(Now));
        Assert.Null(session.Aftermath);
        Assert.False(session.ClearAftermath(Now));
    }

    [Theory]
    [InlineData(new string[0], 5, 2)]
    [InlineData(new[] { "knees" }, 5, 2)]
    [InlineData(new[] { "glutes" }, 0, 2)]
    [InlineData(new[] { "glutes" }, 11, 2)]
    [InlineData(new[] { "glutes" }, 5, 0)]
    [InlineData(new[] { "glutes" }, 5, 15)]
    public void An_aftermath_sheet_is_checked(string[] zones, int intensity, int days) =>
        Assert.Throws<ArgumentException>(() => Wod().SetAftermath(new(zones, intensity, days, false, null), Now));

    [Fact]
    public void Photos_are_limited_and_removed_by_id()
    {
        var session = Wod();
        var photos = Enumerable.Range(0, SportSessionPhoto.MaxPhotos).Select(i => session.AddPhoto($"p{i}.jpg", "image/jpeg", Now)).ToList();
        Assert.Throws<ArgumentException>(() => session.AddPhoto("p7.jpg", "image/jpeg", Now));
        Assert.Equal("p2.jpg", session.RemovePhoto(photos[2].Id, Now));
        Assert.Null(session.RemovePhoto(Guid.NewGuid(), Now));
        Assert.Equal(SportSessionPhoto.MaxPhotos + 0, session.AddPhoto("p8.jpg", "image/png", Now).Position);
        Assert.Throws<ArgumentException>(() => Wod().AddPhoto("x.gif", "image/gif", Now));
    }

    [Fact]
    public void Garmin_values_never_touch_the_follow_up()
    {
        var session = Wod();
        session.SetNotes("Tableau en photo", Now);
        session.AddPhoto("board.jpg", "image/jpeg", Now);
        session.SetLoads([new(Guid.NewGuid(), 40, 5, 8, null)], Now);
        session.SetAftermath(new(["glutes"], 6, 2, false, null), Now);
        session.ApplyGarmin(new GarminActivityValues(7, "hiit", null, "crossfit", Today, Start, Start.AddMinutes(48), 46, null, 610, 8, null,
            140, 172, null, null, null, null, null, null), Today, Now);
        Assert.Equal("Tableau en photo", session.Notes);
        Assert.Single(session.Photos);
        Assert.Single(session.Loads);
        Assert.NotNull(session.Aftermath);
    }
}
