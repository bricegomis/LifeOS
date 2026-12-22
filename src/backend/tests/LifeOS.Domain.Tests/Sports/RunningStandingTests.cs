using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

/// <summary>ADR 0044: a stop is 14 days or more without running; a step reached stays reached.</summary>
public sealed class RunningStandingTests
{
    // A Tuesday.
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static RunDay Run(int daysAgo, decimal? km = 5) => new(Today.AddDays(-daysAgo), km);

    /// <summary>A run every week from <paramref name="from"/> to <paramref name="to"/> days ago.</summary>
    private static IEnumerable<RunDay> Weekly(int from, int to, decimal km = 5)
    {
        for (var ago = from; ago >= to; ago -= 7) yield return Run(ago, km);
    }

    [Fact]
    public void Without_a_run_nothing_is_reached()
    {
        var s = RunningStanding.Compute([], Today);
        Assert.Null(s.Current);
        Assert.Null(s.Record);
        Assert.Null(s.NextLongRunKm);
        Assert.Empty(s.Stops);
        Assert.All(s.Steps, step => Assert.False(step.Reached || step.ExpectedOn is not null));
        Assert.Equal(RunningStanding.WeekCount, s.Weeks.Count);
        Assert.Equal((0, 0), (s.WeeksRun, s.WeeksCounted));
    }

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    public void Fourteen_days_between_two_runs_make_a_stop(int gap, bool stop)
    {
        var s = RunningStanding.Compute([Run(3 + gap), Run(3)], Today);
        Assert.Equal(stop ? 1 : 0, s.Stops.Count);
        Assert.Equal(stop ? 3 : 3 + gap, s.Current!.Days);
        if (stop) Assert.Equal((Today.AddDays(-3 - gap), Today.AddDays(-3), gap), (s.Stops[0].LastRunOn, s.Stops[0].ResumedOn, s.Stops[0].Days));
    }

    [Theory]
    [InlineData(13, true)]
    [InlineData(14, false)]
    public void Without_a_run_for_fourteen_days_the_current_stretch_ends_and_the_stop_goes_on(int ago, bool running)
    {
        var s = RunningStanding.Compute([Run(ago + 7), Run(ago)], Today);
        Assert.Equal(running, s.Current is not null);
        if (running) return;
        Assert.Null(Assert.Single(s.Stops).ResumedOn);
        Assert.Equal(ago, s.Stops[0].Days);
        Assert.Equal(7, s.Record!.Days);
        Assert.All(s.Steps, step => Assert.Null(step.ExpectedOn));
    }

    [Fact]
    public void A_step_reached_before_a_stop_stays_reached_and_the_next_ones_get_a_date()
    {
        // 91 days without a stop, a stop of 21 days, then 28 days running.
        var s = RunningStanding.Compute([.. Weekly(140, 49), .. Weekly(28, 0)], Today);
        Assert.Equal((28, 91), (s.Current!.Days, s.Record!.Days));
        Assert.Equal([true, true, true, false, false], s.Steps.Select(x => x.Reached));
        Assert.Null(s.Steps[0].ExpectedOn);
        Assert.Equal(Today.AddDays(28), s.Steps[1].ExpectedOn);
        Assert.Equal(Today.AddDays(182 - 28), s.Steps[3].ExpectedOn);
    }

    [Fact]
    public void The_next_long_run_is_ten_percent_over_the_longest_of_the_last_thirty_days_rounded_down()
    {
        var s = RunningStanding.Compute([Run(30, 12), Run(24, 8.2m), Run(2, 6)], Today);
        Assert.Equal(8.2m, s.LongestRecent!.DistanceKm);
        Assert.Equal(9.0m, s.NextLongRunKm);
        Assert.Equal(12m, s.LongestKm);
        Assert.Null(RunningStanding.Compute([Run(2, null)], Today).NextLongRunKm);
    }

    [Fact]
    public void A_longer_run_than_usual_is_shown_beside_the_stop_that_follows_it_within_three_weeks()
    {
        var s = RunningStanding.Compute([Run(60, 7), Run(50, 10.2m), Run(43, 5), Run(20, 5), Run(13, 5.4m)], Today);
        Assert.Equal(1, s.SpikeCount);
        var spike = Assert.Single(s.Stops).Spike!;
        Assert.Equal((Today.AddDays(-50), 46, 7m), (spike.Date, spike.Percent, spike.LongestBeforeKm));

        var far = RunningStanding.Compute([Run(80, 7), Run(72, 10.2m), Run(60, 5), Run(50, 5), Run(20, 5), Run(8, 5)], Today);
        Assert.Null(Assert.Single(far.Stops).Spike);
    }

    [Fact]
    public void Distances_count_every_run_that_covers_them_and_a_gps_short_of_the_half_still_counts()
    {
        var s = RunningStanding.Compute([Run(9, 21.05m), Run(5, 10), Run(5, 4.9m), Run(1, null)], Today);
        Assert.Equal([2, 2, 1, 1, 0], s.Distances.Select(d => d.Runs));
        Assert.Equal(Today.AddDays(-9), s.Distances[3].FirstOn);
        Assert.Null(s.Distances[4].FirstOn);
    }

    [Fact]
    public void Weeks_are_counted_from_the_first_run_without_the_current_one()
    {
        // Monday 21 is the current week; runs in the weeks of 30 November and 14 December.
        var s = RunningStanding.Compute([Run(20, 4), Run(6, 5), Run(4, 6), Run(0, 3)], Today);
        Assert.Equal((2, 3), (s.WeeksRun, s.WeeksCounted));
        Assert.Equal(new DateOnly(2026, 12, 21), s.Weeks[^1].Monday);
        Assert.Equal((3m, 11m, 0m), (s.Weeks[^1].Km, s.Weeks[^2].Km, s.Weeks[^3].Km));
    }

    [Fact]
    public void Activity_averages_twelve_full_weeks_and_can_leave_walking_out()
    {
        var monday = new DateOnly(2026, 12, 14);
        var s = ActivityStanding.Compute([
            new ActivityDay(monday, "running", 100, 10), new ActivityDay(monday.AddDays(2), "walking", 60, 4),
            new ActivityDay(Today, "running", 500, 50), new ActivityDay(new DateOnly(2025, 12, 31), "cycling", 300, 60)], Today);
        Assert.Equal(26, s.Weeks.Count);
        Assert.Equal((monday, 160, 60), (s.Weeks[^1].Monday, s.Weeks[^1].Minutes, s.Weeks[^1].WalkingMinutes));
        Assert.Equal(new ActivitySummary(13, 1, 50), s.All);
        Assert.Equal(new ActivitySummary(8, 0, 50), s.WithoutWalking);
        Assert.Equal(["running", "walking"], s.Sports.Select(v => v.Sport));
        Assert.Equal((600, 60m, 2), (s.Sports[0].Minutes, s.Sports[0].DistanceKm, s.Sports[0].Sessions));
    }
}
