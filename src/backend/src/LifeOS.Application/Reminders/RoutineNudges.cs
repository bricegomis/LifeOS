using LifeOS.Domain.Reminders;

namespace LifeOS.Application.Reminders;

/// <summary>A sport routine planned today and not done yet, with the sets ticked in its best pass of the day.</summary>
public sealed record RoutineProgress(string Name, string? Moment, int SetsDone, int SetsTotal);

/// <summary>
/// « Routines à avancer » (ADR 0034): at the times the account chose, the sport routines of the day that are behind. The sets
/// are expected little by little: at the i-th of n times, i / (n + 1) of them (a quarter, a half, three quarters with three
/// times). A routine on pace is left alone.
/// </summary>
public static class RoutineNudges
{
    /// <summary>The chosen time that has come, the latest one when two are close; null when none.</summary>
    public static TimeOnly? DueAt(IReadOnlyList<TimeOnly> times, TimeOnly now)
    {
        var due = times.Where(t => ReminderSettings.IsDue(t, now)).ToList();
        return due.Count == 0 ? null : due.Max();
    }

    /// <summary>What to say at <paramref name="at"/>, one of <paramref name="times"/>; null when every routine is on pace.</summary>
    public static ReminderMessage? Compose(IReadOnlyList<RoutineProgress> routines, IReadOnlyList<TimeOnly> times, TimeOnly at)
    {
        var rank = times.Count(t => t <= at);
        var lines = routines.Where(r => at >= ExpectedFrom(r.Moment) && r.SetsDone * (times.Count + 1) < r.SetsTotal * rank)
            .Select(r => $"{r.Name} : {r.SetsDone} sur {r.SetsTotal} série{(r.SetsTotal > 1 ? "s" : "")}").ToList();
        return lines.Count == 0 ? null : new ReminderMessage("Routines à avancer", string.Join("\n", lines), "#/today");
    }

    /// <summary>A routine of a moment is not late before it: noon from 14:00, evening from 18:00.</summary>
    private static TimeOnly ExpectedFrom(string? moment) => moment switch
    {
        "midi" => new TimeOnly(14, 0),
        "soir" => new TimeOnly(18, 0),
        _ => TimeOnly.MinValue,
    };
}
