using LifeOS.Domain.Reminders;

namespace LifeOS.Application.Reminders;

/// <summary>A todo, a household routine or a sport session of the plan due today at a time, with a notification asked (ADR 0034, ADR 0036).</summary>
/// <param name="Kind">todo, routine or session.</param>
public sealed record TimedTask(string Kind, Guid Id, string Title, TimeOnly At, int RemindMinutesBefore, int? DurationMinutes);

/// <summary>A notification to send once: its key names what it is about, so a second run does not send it again.</summary>
public sealed record KeyedReminder(string Key, ReminderMessage Message);

/// <summary>
/// The notifications of the tasks with a time (ADR 0034): each is due at its time minus its lead, within the 45 minutes of
/// <see cref="ReminderSettings.Window"/>; a new time or lead is a new key, so a changed task notifies again.
/// </summary>
public static class TimedTaskReminders
{
    public static IReadOnlyList<KeyedReminder> Due(IEnumerable<TimedTask> tasks, DateOnly day, TimeOnly now) =>
        tasks.Where(t => ReminderSettings.IsDue(NotifyAt(t.At, t.RemindMinutesBefore), now))
            .OrderBy(t => t.At).ThenBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(t => new KeyedReminder($"{t.Kind}:{t.Id}:{day:yyyy-MM-dd}:{t.At:HH\\:mm}:{t.RemindMinutesBefore}", Message(t)))
            .ToList();

    /// <summary>The time minus the lead, never before midnight.</summary>
    public static TimeOnly NotifyAt(TimeOnly at, int lead) =>
        at.ToTimeSpan() >= TimeSpan.FromMinutes(lead) ? at.AddMinutes(-lead) : TimeOnly.MinValue;

    public static ReminderMessage Message(TimedTask t)
    {
        var body = $"À {t.At:HH\\:mm}" + (t.RemindMinutesBefore switch
        {
            0 => "",
            60 => ", dans 1 h",
            var lead => $", dans {lead} min",
        });
        if (t.DurationMinutes is { } minutes) body += $" · {Duration(minutes)}";
        var title = t.Title.Length > SentNotification.MaxTitleLength ? t.Title[..(SentNotification.MaxTitleLength - 1)] + "…" : t.Title;
        return new ReminderMessage(title, body, t.Kind switch
        {
            "routine" => $"#/tasks/routine/{t.Id}",
            "session" => "#/planning",
            _ => $"#/tasks/todo/{t.Id}",
        });
    }

    private static string Duration(int minutes) => minutes switch
    {
        < 60 => $"{minutes} min",
        _ when minutes % 60 == 0 => $"{minutes / 60} h",
        _ => $"{minutes / 60} h {minutes % 60:00}",
    };
}
