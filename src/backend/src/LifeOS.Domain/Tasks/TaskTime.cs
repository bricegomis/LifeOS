namespace LifeOS.Domain.Tasks;

/// <summary>The time of a todo or a household routine and when to be notified (ADR 0034).</summary>
public static class TaskTime
{
    /// <summary>Minutes before the time a notification may be sent: at the time, 15 minutes or 1 hour before.</summary>
    public static readonly IReadOnlyList<int> Leads = [0, 15, 60];

    /// <returns>The time to the minute and the lead; no time means no notification.</returns>
    public static (TimeOnly? At, int? RemindMinutesBefore) Check(TimeOnly? at, int? remindMinutesBefore)
    {
        if (at is not { } time) return (null, null);
        if (remindMinutesBefore is { } lead && !Leads.Contains(lead))
            throw new ArgumentException("Me prévenir : à l'heure (0), 15 ou 60 minutes avant.");
        return (new TimeOnly(time.Hour, time.Minute), remindMinutesBefore);
    }
}
