namespace LifeOS.Domain.Sports;

/// <param name="Won">Reached in a week once: it stays won.</param>
public sealed record ChallengeLevel(int Target, bool Won);

/// <summary>
/// This week of a challenge with levels (ADR 0044), computed on read. A week is won when its total reaches the level asked that
/// week; a missed week changes nothing. Once a week is won at the current level, the next one is proposed until the user answers.
/// </summary>
public sealed record ChallengeWeek(DateOnly Monday, int Total, int Target, IReadOnlyList<ChallengeLevel> Levels, int WeeksWon,
    DateOnly? LastWonAtLevel, int? NextWeekTarget, int? ProposedTarget)
{
    public bool Reached => Total >= Target;
    /// <summary>Rank of the target among the levels, from 1; 0 when it is no longer in the list.</summary>
    public int Level => Levels.TakeWhile(level => level.Target != Target).Count() is var rank && rank < Levels.Count ? rank + 1 : 0;

    /// <summary>Null when the challenge is stopped or has no level this week.</summary>
    public static ChallengeWeek? Compute(DailyChallenge challenge, IReadOnlyDictionary<DateOnly, int> dayTotals, DateOnly today)
    {
        var monday = SportWeek.Monday(today);
        if (!challenge.IsActive || challenge.WeeklyTargetOn(monday) is not { } target) return null;
        var weekTotals = dayTotals.GroupBy(day => SportWeek.Monday(day.Key)).ToDictionary(week => week.Key, week => week.Sum(day => day.Value));
        var won = weekTotals.Where(week => challenge.WeeklyTargetOn(week.Key) <= week.Value)
            .Select(week => (Monday: week.Key, Target: challenge.WeeklyTargetOn(week.Key)!.Value)).ToList();
        var best = won.Count == 0 ? 0 : won.Max(week => week.Target);

        var latest = challenge.LatestWeeklyTarget!;
        int? nextWeek = latest.ValidFrom > monday ? latest.Target : null;
        int? proposed = null;
        var wonHere = won.Where(week => week.Monday >= latest.ValidFrom && week.Target == target).Select(week => (DateOnly?)week.Monday).Max();
        if (nextWeek is null && wonHere is { } lastWon && (challenge.LevelKeptOn is not { } kept || lastWon > kept))
            proposed = challenge.WeeklyLevels.Cast<int?>().FirstOrDefault(level => level > target);

        return new ChallengeWeek(monday, weekTotals.GetValueOrDefault(monday), target,
            challenge.WeeklyLevels.Select(level => new ChallengeLevel(level, level <= best)).ToList(), won.Count, wonHere, nextWeek, proposed);
    }
}
