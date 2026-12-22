namespace LifeOS.Domain.Sports;

/// <summary>One logged session, for the time spent on sport.</summary>
public sealed record ActivityDay(DateOnly Date, string Sport, int Minutes, decimal? DistanceKm);

/// <summary>Minutes of sport in a full week, and the walking part of them, which the screen can take off.</summary>
public sealed record ActivityWeek(DateOnly Monday, int Minutes, int WalkingMinutes);

/// <summary>Mean over the last full weeks, and how many full weeks of the year reach <see cref="ActivityStanding.WeeklyMinutes"/>.</summary>
public sealed record ActivitySummary(int AverageMinutes, int WeeksReached, int WeeksCounted);

public sealed record SportVolume(string Sport, int Minutes, decimal DistanceKm, int Sessions);

/// <summary>« Où j'en suis », every sport together (ADR 0045), computed on read. The current week is never counted: it is not over.</summary>
public sealed record ActivityStanding(IReadOnlyList<ActivityWeek> Weeks, ActivitySummary All, ActivitySummary WithoutWalking,
    int Year, IReadOnlyList<SportVolume> Sports)
{
    /// <summary>WHO's lower bound for an adult, moderate activity: 150 minutes a week.</summary>
    public const int WeeklyMinutes = 150;
    public const int WeekCount = 26;
    public const int AverageWeeks = 12;

    /// <summary>First day of sessions needed to compute the standing.</summary>
    public static DateOnly From(DateOnly today)
    {
        var weeks = SportWeek.Monday(today).AddDays(-7 * WeekCount);
        var year = new DateOnly(today.Year, 1, 1);
        return weeks < year ? weeks : year;
    }

    public static ActivityStanding Compute(IReadOnlyCollection<ActivityDay> sessions, DateOnly today)
    {
        var current = SportWeek.Monday(today);
        var byMonday = sessions.ToLookup(s => SportWeek.Monday(s.Date));
        ActivityWeek Week(DateOnly monday) => new(monday, byMonday[monday].Sum(s => s.Minutes),
            byMonday[monday].Where(s => s.Sport == "walking").Sum(s => s.Minutes));

        var weeks = Enumerable.Range(1, WeekCount).Select(i => Week(current.AddDays(-7 * (WeekCount + 1 - i)))).ToList();
        // The weeks of the year are those starting in it.
        var firstMonday = SportWeek.Monday(new DateOnly(today.Year, 1, 1).AddDays(6));
        var ofYear = Enumerable.Range(0, 53).Select(i => firstMonday.AddDays(7 * i)).Where(m => m < current).Select(Week).ToList();

        ActivitySummary Summary(Func<ActivityWeek, int> minutes) => new(
            (int)Math.Round(weeks.TakeLast(AverageWeeks).Average(minutes)),
            ofYear.Count(w => minutes(w) >= WeeklyMinutes), ofYear.Count);

        var sports = sessions.Where(s => s.Date.Year == today.Year && s.Date <= today).GroupBy(s => s.Sport)
            .Select(g => new SportVolume(g.Key, g.Sum(s => s.Minutes), g.Sum(s => s.DistanceKm ?? 0), g.Count()))
            .OrderByDescending(v => v.Minutes).ThenBy(v => v.Sport, StringComparer.Ordinal).ToList();
        return new ActivityStanding(weeks, Summary(w => w.Minutes), Summary(w => w.Minutes - w.WalkingMinutes), today.Year, sports);
    }
}
