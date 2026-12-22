namespace LifeOS.Domain.Sports;

/// <summary>One run: its day and its distance, when it has one.</summary>
public sealed record RunDay(DateOnly Date, decimal? DistanceKm);

/// <summary>A run clearly longer than the longest one of the 30 days before it (ADR 0044).</summary>
public sealed record RunningSpike(DateOnly Date, decimal DistanceKm, decimal LongestBeforeKm, int Percent);

/// <summary>
/// A stop: <see cref="RunningStanding.StopDays"/> days or more between two runs. <see cref="ResumedOn"/> is null while it lasts;
/// <see cref="Spike"/> is the longer-than-usual run that came shortly before it: a hint, never a cause.
/// </summary>
public sealed record RunningStop(DateOnly LastRunOn, DateOnly? ResumedOn, int Days, RunningSpike? Spike);

/// <summary>A time without a stop, from its first run to its last one (or today while it lasts).</summary>
public sealed record RunningStretch(DateOnly From, DateOnly To, int Days);

/// <summary>A step of the « Courir sans arrêt » ladder: once reached it stays reached.</summary>
public sealed record RunningStep(int Days, bool Reached, DateOnly? ExpectedOn);

/// <summary>A distance of the ladder with the runs that covered it.</summary>
public sealed record RunningDistance(string Code, decimal Km, int Runs, DateOnly? FirstOn);

/// <summary>Kilometres run in a week, Monday first.</summary>
public sealed record RunningWeek(DateOnly Monday, decimal Km, int Runs);

/// <summary>
/// « Où j'en suis » for running (ADR 0044), computed on read from the logged sessions: how long the profile has run without
/// stopping, the distances already covered, the longest next run to stay under the 10 % mark, the weeks and the stops.
/// </summary>
public sealed record RunningStanding(RunningStretch? Current, RunningStretch? Record, IReadOnlyList<RunningStep> Steps,
    IReadOnlyList<RunningDistance> Distances, decimal? LongestKm, RunDay? LongestRecent, decimal? NextLongRunKm,
    IReadOnlyList<RunningWeek> Weeks, int WeeksRun, int WeeksCounted, IReadOnlyList<RunningStop> Stops, int SpikeCount)
{
    /// <summary>Days without running that make a stop (user decision, 2026-12-22: 14 for now, maybe fewer later).</summary>
    public const int StopDays = 14;
    /// <summary>A run is compared with the longest one of this many days before it (BJSM 2025).</summary>
    public const int RecentDays = 30;
    /// <summary>A longer-than-usual run is shown beside a stop starting within this many days.</summary>
    public const int SpikeLinkDays = 21;
    public const decimal SpikeFactor = 1.1m;
    public const int WeekCount = 104;

    public static readonly IReadOnlyList<int> StepDays = [28, 56, 84, 182, 365];

    /// <summary>A half marathon and a marathon count from 21 and 42 km: a GPS track of the exact distance often falls a little short.</summary>
    public static readonly IReadOnlyList<(string Code, decimal Km, decimal CountsFrom)> Ladder =
        [("5k", 5m, 5m), ("10k", 10m, 10m), ("15k", 15m, 15m), ("half", 21.1m, 21m), ("marathon", 42.195m, 42m)];

    public static RunningStanding Compute(IEnumerable<RunDay> runs, DateOnly today)
    {
        var all = runs.Where(r => r.Date <= today).OrderBy(r => r.Date).ToList();
        var days = all.GroupBy(r => r.Date).Select(g => new RunDay(g.Key, g.Max(r => r.DistanceKm))).ToList();
        var spikes = Spikes(days);
        var (stretches, stops) = Split(days, spikes, today);

        var current = stops.Any(s => s.ResumedOn is null) ? null : stretches.LastOrDefault();
        var record = stretches.OrderByDescending(s => s.Days).ThenByDescending(s => s.From).FirstOrDefault();
        var steps = StepDays.Select(n => new RunningStep(n, record is not null && record.Days >= n,
            current is not null && current.Days < n ? current.From.AddDays(n) : null)).ToList();
        var distances = Ladder.Select(d =>
        {
            var covered = all.Where(r => r.DistanceKm >= d.CountsFrom).ToList();
            return new RunningDistance(d.Code, d.Km, covered.Count, covered.Count > 0 ? covered[0].Date : null);
        }).ToList();
        var recent = days.Where(r => r.DistanceKm > 0 && r.Date > today.AddDays(-RecentDays))
            .OrderByDescending(r => r.DistanceKm).ThenByDescending(r => r.Date).FirstOrDefault();
        var (weeks, weeksRun, weeksCounted) = ByWeek(all, today);

        return new RunningStanding(current, record, steps, distances, all.Max(r => r.DistanceKm), recent,
            recent?.DistanceKm is { } km ? Math.Floor(km * SpikeFactor * 10) / 10 : null,
            weeks, weeksRun, weeksCounted, stops, spikes.Count);
    }

    /// <summary>The runs more than 10 % longer than the longest one of the 30 days before; without a run in those days there is nothing to compare.</summary>
    private static List<RunningSpike> Spikes(List<RunDay> days)
    {
        var spikes = new List<RunningSpike>();
        foreach (var day in days)
        {
            if (day.DistanceKm is not { } km) continue;
            var before = days.Where(d => d.Date < day.Date && d.Date >= day.Date.AddDays(-RecentDays)).Max(d => d.DistanceKm);
            if (before is > 0 && km > before * SpikeFactor)
                spikes.Add(new RunningSpike(day.Date, km, before.Value, (int)Math.Round((km / before.Value - 1) * 100)));
        }
        return spikes;
    }

    private static (List<RunningStretch> Stretches, List<RunningStop> Stops) Split(List<RunDay> days, List<RunningSpike> spikes, DateOnly today)
    {
        var stretches = new List<RunningStretch>();
        var stops = new List<RunningStop>();
        if (days.Count == 0) return (stretches, stops);
        var from = days[0].Date;
        for (var i = 0; i < days.Count; i++)
        {
            var last = days[i].Date;
            DateOnly? next = i + 1 < days.Count ? days[i + 1].Date : null;
            var gap = (next ?? today).DayNumber - last.DayNumber;
            if (gap >= StopDays)
            {
                stretches.Add(Stretch(from, last));
                stops.Add(new RunningStop(last, next, gap,
                    spikes.LastOrDefault(s => s.Date <= last && s.Date >= last.AddDays(-SpikeLinkDays))));
                if (next is { } resumed) from = resumed;
            }
            else if (next is null) stretches.Add(Stretch(from, today));
        }
        stops.Reverse();
        return (stretches, stops);
    }

    private static RunningStretch Stretch(DateOnly from, DateOnly to) => new(from, to, to.DayNumber - from.DayNumber);

    /// <summary>
    /// Two years of weeks ending with the current one; the share of weeks with a run leaves out the current week and
    /// what comes before the first run.
    /// </summary>
    private static (List<RunningWeek> Weeks, int Run, int Counted) ByWeek(List<RunDay> all, DateOnly today)
    {
        var current = SportWeek.Monday(today);
        var byMonday = all.ToLookup(r => SportWeek.Monday(r.Date));
        var weeks = Enumerable.Range(0, WeekCount).Select(i => current.AddDays(-7 * (WeekCount - 1 - i)))
            .Select(monday => new RunningWeek(monday, byMonday[monday].Sum(r => r.DistanceKm ?? 0), byMonday[monday].Count())).ToList();
        if (all.Count == 0) return (weeks, 0, 0);
        var first = SportWeek.Monday(all[0].Date);
        var counted = weeks.Where(w => w.Monday >= first && w.Monday < current).ToList();
        return (weeks, counted.Count(w => w.Runs > 0), counted.Count);
    }
}
