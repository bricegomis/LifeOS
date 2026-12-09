namespace LifeOS.Application.Reminders;

/// <summary>A daily challenge or a sport routine not done today whose streak is running.</summary>
public sealed record RunningStreak(string Name, int Streak, int JokersLeft);

/// <summary>A count goal of the week (sessions, sessions of a template or of a sport), with what is done so far.</summary>
public sealed record CountGoal(string Label, decimal Target, decimal Achieved);

/// <summary>Sport notifications of ADR 0034: « Série en jeu » and the weekly goals line of the evening summary.</summary>
public static class SportReminders
{
    /// <summary>A streak is at stake from this length.</summary>
    public const int MinStreak = 3;

    /// <summary>« Série en jeu »: the streaks of 3 days or more not kept yet today, longest first; null when none.</summary>
    public static ReminderMessage? StreaksAtStake(IReadOnlyList<RunningStreak> streaks)
    {
        var lines = streaks.Where(s => s.Streak >= MinStreak).OrderByDescending(s => s.Streak).ThenBy(s => s.Name)
            .Select(s => $"{s.Name} : série de {s.Streak} jours, {Jokers(s.JokersLeft)}").ToList();
        return lines.Count == 0 ? null : new ReminderMessage("Série en jeu", string.Join("\n", lines), "#/sports");
    }

    /// <summary>
    /// One line per goal that can only be reached with a session each day left, today included, or no longer at all;
    /// <paramref name="today"/> is a day of the week of the goals.
    /// </summary>
    public static IReadOnlyList<string> GoalLines(IReadOnlyList<CountGoal> goals, DateOnly today)
    {
        var daysLeft = 7 - ((int)today.DayOfWeek + 6) % 7;
        var lines = new List<string>();
        foreach (var goal in goals)
        {
            var missing = (int)Math.Ceiling(goal.Target - goal.Achieved);
            if (missing <= 0 || missing < daysLeft) continue;
            lines.Add(missing > daysLeft
                ? $"{goal.Label} : hors d'atteinte cette semaine"
                : daysLeft == 1 ? $"{goal.Label} : encore 1 séance aujourd'hui"
                : $"{goal.Label} : {missing} séances en {daysLeft} jours");
        }
        return lines;
    }

    private static string Jokers(int left) => left switch { 0 => "plus de joker", 1 => "1 joker restant", _ => $"{left} jokers restants" };
}
