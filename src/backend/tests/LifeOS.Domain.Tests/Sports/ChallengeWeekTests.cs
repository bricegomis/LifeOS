using LifeOS.Domain.Sports;

namespace LifeOS.Domain.Tests.Sports;

public sealed class ChallengeWeekTests
{
    // Monday 7 December 2026.
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static DailyChallenge Pullups(DateOnly start, params int[] levels)
    {
        var challenge = DailyChallenge.Create(Guid.NewGuid(), Guid.NewGuid(), "Tractions", "reps", 10, 1, start);
        challenge.SetWeeklyLevels(levels, start);
        return challenge;
    }

    private static Dictionary<DateOnly, int> Totals(params (int Day, int Total)[] days) => days.ToDictionary(d => Monday.AddDays(d.Day), d => d.Total);

    [Fact]
    public void The_first_level_applies_this_week_and_sets_the_daily_target()
    {
        var challenge = Pullups(Monday.AddDays(2), 45, 35, 35);
        Assert.Equal([35, 45], challenge.WeeklyLevels);
        Assert.Equal(5, challenge.RuleOn(Monday.AddDays(2)).DailyTarget);
        Assert.Equal(1, challenge.RuleOn(Monday.AddDays(2)).JokersPerWeek);

        var week = ChallengeWeek.Compute(challenge, Totals((0, 20), (2, 10)), Monday.AddDays(2))!;
        Assert.Equal((30, 35, 1, false), (week.Total, week.Target, week.Level, week.Reached));
        Assert.Null(week.ProposedTarget);
        Assert.Null(ChallengeWeek.Compute(Pullups(Monday), Totals((0, 20)), Monday));
    }

    [Fact]
    public void A_won_week_proposes_the_next_level_and_a_missed_one_takes_nothing_back()
    {
        var challenge = Pullups(Monday, 35, 45);
        var totals = Totals((0, 20), (3, 15), (8, 4), (15, 4));
        var later = ChallengeWeek.Compute(challenge, totals, Monday.AddDays(16))!;
        Assert.Equal(45, later.ProposedTarget);
        Assert.Equal(1, later.WeeksWon);
        Assert.Equal([true, false], later.Levels.Select(l => l.Won));
    }

    [Fact]
    public void Accepting_starts_this_week_or_next_monday_when_the_week_is_already_won()
    {
        var tuesday = Monday.AddDays(8);
        var early = Pullups(Monday, 35, 45);
        early.ChangeWeeklyLevel(45, 4, tuesday);
        Assert.Equal(45, early.WeeklyTargetOn(tuesday));
        Assert.Equal(35, early.WeeklyTargetOn(Monday));
        Assert.Equal((5, 7), (early.RuleOn(Monday.AddDays(7)).DailyTarget, early.RuleOn(tuesday).DailyTarget));

        var reached = Pullups(Monday, 35, 45);
        reached.ChangeWeeklyLevel(45, 36, Monday.AddDays(4));
        var week = ChallengeWeek.Compute(reached, Totals((0, 36)), Monday.AddDays(4))!;
        Assert.Equal((35, 45, (int?)null), (week.Target, week.NextWeekTarget, week.ProposedTarget));
        Assert.Equal((5, 7), (reached.RuleOn(Monday.AddDays(6)).DailyTarget, reached.RuleOn(Monday.AddDays(7)).DailyTarget));

        // Changing one's mind before Monday cancels the coming level, its daily target included.
        reached.ChangeWeeklyLevel(35, 36, Monday.AddDays(5));
        Assert.Equal((35, 5), (reached.WeeklyTargetOn(Monday.AddDays(7)), reached.RuleOn(Monday.AddDays(7)).DailyTarget));
    }

    [Fact]
    public void Staying_hides_the_proposal_until_another_week_is_won()
    {
        var challenge = Pullups(Monday, 35, 45);
        var totals = Totals((0, 40));
        challenge.KeepWeeklyLevel(totals, Monday.AddDays(8));
        Assert.Null(ChallengeWeek.Compute(challenge, totals, Monday.AddDays(8))!.ProposedTarget);
        totals[Monday.AddDays(9)] = 35;
        Assert.Equal(45, ChallengeWeek.Compute(challenge, totals, Monday.AddDays(9))!.ProposedTarget);
    }

    [Fact]
    public void A_lower_level_applies_at_once_and_won_levels_stay_won()
    {
        var challenge = Pullups(Monday, 35, 45, 55);
        challenge.ChangeWeeklyLevel(45, 0, Monday);
        challenge.ChangeWeeklyLevel(35, 10, Monday.AddDays(9));
        var week = ChallengeWeek.Compute(challenge, Totals((1, 46), (8, 10)), Monday.AddDays(9))!;
        Assert.Equal((35, 1), (week.Target, week.Level));
        Assert.Equal([true, true, false], week.Levels.Select(l => l.Won));
        Assert.Null(week.ProposedTarget);
    }

    [Fact]
    public void Editing_the_list_keeps_the_current_level_or_the_nearest_below()
    {
        var challenge = Pullups(Monday, 35, 45);
        challenge.ChangeWeeklyLevel(45, 0, Monday);
        challenge.SetWeeklyLevels([40, 45, 60], Monday.AddDays(1));
        Assert.Equal(45, challenge.WeeklyTargetOn(Monday.AddDays(1)));
        challenge.SetWeeklyLevels([30, 40, 60], Monday.AddDays(1));
        Assert.Equal(40, challenge.WeeklyTargetOn(Monday.AddDays(1)));
        challenge.SetWeeklyLevels([], Monday.AddDays(1));
        Assert.Null(challenge.WeeklyTargetOn(Monday.AddDays(1)));
        Assert.Throws<ArgumentException>(() => challenge.SetWeeklyLevels([0], Monday));
        Assert.Throws<ArgumentException>(() => challenge.ChangeWeeklyLevel(12, 0, Monday));
    }

    [Fact]
    public void A_pause_breaks_no_streak_and_uses_no_joker()
    {
        var challenge = DailyChallenge.Create(Guid.NewGuid(), Guid.NewGuid(), "Pompes", "reps", 20, 1, Monday);
        var pause = ChallengePause.Start(challenge.HouseholdId, challenge.MemberProfileId, Monday.AddDays(2));
        Assert.False(ChallengePause.Start(challenge.HouseholdId, challenge.MemberProfileId, Monday).End(Monday));
        Assert.True(pause.End(Monday.AddDays(5)));
        var progress = ChallengeProgress.Compute(challenge, Totals((0, 20), (1, 20), (3, 20), (5, 20)), Monday.AddDays(5), Monday, [pause]);
        Assert.Equal((4, 1), (progress.Streak, progress.JokersLeftThisWeek));
        Assert.Equal([ChallengeDayStatus.Paused, ChallengeDayStatus.Reached, ChallengeDayStatus.Paused],
            progress.Calendar.Skip(2).Take(3).Select(day => day.Status));
    }
}
