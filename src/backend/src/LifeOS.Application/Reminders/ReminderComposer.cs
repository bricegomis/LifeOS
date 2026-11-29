namespace LifeOS.Application.Reminders;

/// <summary>A sport routine planned today and not done yet, with its moment (null: during the day).</summary>
public sealed record ReminderRoutine(string Name, string? Moment);

/// <summary>
/// What the reminders of a day read from the published contracts (ADR 0024): supplements left per moment (matin, midi,
/// soir, choix), sport routines left, todos and household routines due today or late, and whether the day's health
/// check-in is done.
/// </summary>
public sealed record ReminderDay(IReadOnlyDictionary<string, int> SupplementsLeft, IReadOnlyList<ReminderRoutine> RoutinesLeft,
    int TasksToday, int TasksLate, bool CheckinDone);

/// <summary>The notification to send: a title and a short body, and the page it opens.</summary>
public sealed record ReminderMessage(string Title, string Body, string Url);

/// <summary>Which reminders are on (ADR 0024).</summary>
public sealed record ReminderChoices(bool Supplements, bool SportRoutines, bool Tasks, bool EveningRecap);

/// <summary>
/// Writes the reminder of one moment of the day, or nothing when nothing is left (ADR 0024): the supplements of that
/// moment, the sport routines of that moment (those without a moment in the evening), the day's tasks in the morning and
/// the evening recap. Short, and it never names a supplement or a symptom.
/// </summary>
public static class ReminderComposer
{
    private static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
    {
        ["matin"] = "Ce matin",
        ["midi"] = "Ce midi",
        ["soir"] = "Ce soir",
    };

    public static ReminderMessage? Compose(string moment, ReminderChoices choices, ReminderDay day)
    {
        if (!Titles.TryGetValue(moment, out var title)) throw new ArgumentException("Moment : matin, midi ou soir.");
        var lines = new List<string>();
        if (choices.Supplements && day.SupplementsLeft.GetValueOrDefault(moment) is var supplements and > 0)
            lines.Add($"{supplements} prise{Plural(supplements)} à faire");
        if (choices.SportRoutines)
        {
            var routines = day.RoutinesLeft.Where(r => r.Moment == moment || (moment == "soir" && r.Moment is null)).Select(r => r.Name).ToList();
            if (routines.Count > 0) lines.Add($"{string.Join(", ", routines)} à faire");
        }
        if (choices.Tasks && moment == "matin" && day.TasksToday + day.TasksLate > 0)
            lines.Add(TasksLine(day.TasksToday, day.TasksLate));
        if (choices.EveningRecap && moment == "soir")
        {
            var left = day.TasksToday + day.TasksLate + day.RoutinesLeft.Count + day.SupplementsLeft.Values.Sum();
            if (left > 0) lines.Add($"Il reste {left} chose{Plural(left)} à cocher aujourd'hui");
            if (!day.CheckinDone) lines.Add("Bilan santé du jour à faire");
        }
        return lines.Count == 0 ? null : new ReminderMessage(title, string.Join("\n", lines.Distinct()), "#/now");
    }

    private static string TasksLine(int today, int late) => (today, late) switch
    {
        (> 0, > 0) => $"{today} tâche{Plural(today)} aujourd'hui, {late} en retard",
        (> 0, _) => $"{today} tâche{Plural(today)} aujourd'hui",
        _ => $"{late} tâche{Plural(late)} en retard",
    };

    private static string Plural(int count) => count > 1 ? "s" : "";
}
