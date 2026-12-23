using LifeOS.Domain.Households;

namespace LifeOS.Application.Reminders;

/// <summary>What waits for the user, read from the contracts (ADR 0034): Claude's proposals per module, Garmin, statements.</summary>
/// <param name="GarminLastSuccess">Last successful Garmin sync of the account; null when Garmin was never synced.</param>
/// <param name="MissingStatements">Bank accounts whose last month's statement is missing.</param>
/// <param name="SessionsToValidate">Planned sport sessions whose day passed with nothing to validate them (ADR 0036).</param>
/// <param name="PlannedMeals">Meals of the planner proposed by Claude and not decided yet (ADR 0035).</param>
/// <param name="PlannedSessions">Sport sessions of the planner proposed by Claude and not decided yet (ADR 0036).</param>
/// <param name="OutlookFailingSince">Since when the planner's Outlook sync fails (ADR 0038); null when it goes through.</param>
public sealed record PendingFacts(int Recipes, int Exercises, int Screen, int Games, DateTimeOffset? GarminLastSuccess,
    IReadOnlyList<string> MissingStatements, int SessionsToValidate = 0, DateTimeOffset? OutlookFailingSince = null,
    int VideoGames = 0, int Books = 0, int PlannedMeals = 0, int PlannedSessions = 0)
{
    /// <summary>What still waits once the account's switched-off usages (ADR 0044) are left out.</summary>
    public PendingFacts Without(IReadOnlySet<string> off) => this with
    {
        Recipes = off.Contains(Usages.Food) ? 0 : Recipes,
        Exercises = off.Contains(Usages.Sport) ? 0 : Exercises,
        Screen = off.Contains(Usages.Screen) ? 0 : Screen,
        Games = off.Contains(Usages.Games) ? 0 : Games,
        VideoGames = off.Contains(Usages.VideoGames) ? 0 : VideoGames,
        Books = off.Contains(Usages.Reading) ? 0 : Books,
        // Garmin feeds Sport and the sleep of Health: its alert stays while one of them is on.
        GarminLastSuccess = off.Contains(Usages.Sport) && off.Contains(Usages.Health) ? null : GarminLastSuccess,
        MissingStatements = off.Contains(Usages.Budget) ? [] : MissingStatements,
        SessionsToValidate = off.Contains(Usages.Sport) || off.Contains(Usages.Planning) ? 0 : SessionsToValidate,
        PlannedMeals = off.Contains(Usages.Food) || off.Contains(Usages.Planning) ? 0 : PlannedMeals,
        PlannedSessions = off.Contains(Usages.Sport) || off.Contains(Usages.Planning) ? 0 : PlannedSessions,
        OutlookFailingSince = off.Contains(Usages.Planning) ? null : OutlookFailingSince,
    };
}

/// <param name="Group">proposals, garmin (the syncs, Garmin and Outlook, and the sessions Garmin did not validate) or bank: the switch of the morning line.</param>
/// <param name="Url">The page that treats it, as a hash route.</param>
public sealed record PendingItem(string Key, string Group, string Title, string Detail, string Url);

/// <summary>
/// « À traiter » (ADR 0034): items that stay until treated, computed on read. Claude's proposals (the planner's meals and
/// sessions, which wait until decided or expired, then recipes, exercises, films
/// and series, books, board and video games), Garmin with no successful sync for 24 hours, the Outlook sync failing for an hour (ADR 0038), planned
/// sport sessions left « à valider » (ADR 0036), last month's statement missing from the 5th.
/// </summary>
public static class PendingItems
{
    public static readonly TimeSpan GarminLate = TimeSpan.FromHours(24);
    public static readonly TimeSpan OutlookLate = TimeSpan.FromHours(1);
    public static readonly IReadOnlyList<string> Groups = ["proposals", "garmin", "bank"];

    public static IReadOnlyList<PendingItem> From(PendingFacts facts, DateTimeOffset now)
    {
        var items = new List<PendingItem>();
        void Proposal(string key, int count, string one, string many, string url)
        {
            if (count > 0) items.Add(new PendingItem(key, "proposals", count == 1 ? $"1 {one}" : $"{count} {many}", "Proposé par Claude", url));
        }
        if (facts.PlannedMeals + facts.PlannedSessions > 0)
        {
            var parts = new List<string>();
            if (facts.PlannedMeals > 0) parts.Add($"{facts.PlannedMeals} repas");
            if (facts.PlannedSessions > 0) parts.Add(facts.PlannedSessions == 1 ? "1 séance" : $"{facts.PlannedSessions} séances");
            items.Add(new PendingItem("planning", "proposals", $"{string.Join(" et ", parts)} à accepter", "Proposé par Claude dans le Semainier", "#/planning"));
        }
        Proposal("recipes", facts.Recipes, "recette suggérée", "recettes suggérées", "#/recipes?tab=suggested");
        Proposal("exercises", facts.Exercises, "proposition d'exercices", "propositions d'exercices", "#/sports/exercises?tab=proposals");
        Proposal("screen", facts.Screen, "film ou série suggéré", "films et séries suggérés", "#/screen?tab=suggested");
        Proposal("books", facts.Books, "livre suggéré", "livres suggérés", "#/reading?tab=suggested");
        Proposal("games", facts.Games, "jeu de société suggéré", "jeux de société suggérés", "#/games?tab=suggested");
        Proposal("video-games", facts.VideoGames, "jeu vidéo suggéré", "jeux vidéo suggérés", "#/video-games?tab=suggested");
        if (facts.GarminLastSuccess is { } last && now - last >= GarminLate)
        {
            var days = (int)((now - last).TotalDays);
            items.Add(new PendingItem("garmin", "garmin", "Garmin ne se synchronise plus",
                days <= 1 ? "Dernière synchronisation il y a plus de 24 h" : $"Dernière synchronisation il y a {days} jours", "#/sports/garmin"));
        }
        if (facts.OutlookFailingSince is { } failing && now - failing >= OutlookLate)
        {
            var hours = (int)(now - failing).TotalHours;
            items.Add(new PendingItem("outlook", "garmin", "Outlook n'est plus mis à jour",
                (hours < 24 ? $"Depuis {hours} h" : $"Depuis {hours / 24} jour{(hours >= 48 ? "s" : "")}")
                + " : reconnecte ton compte Outlook.com dans Paramètres", "#/settings/calendar"));
        }
        if (facts.SessionsToValidate > 0)
            items.Add(new PendingItem("sessions", "garmin",
                facts.SessionsToValidate == 1 ? "1 séance à valider" : $"{facts.SessionsToValidate} séances à valider",
                "Aucune séance Garmin ne les valide : faite ou pas faite ?", "#/today"));
        if (facts.MissingStatements.Count > 0)
            items.Add(new PendingItem("bank", "bank", "Relevé bancaire du mois dernier à importer",
                string.Join(", ", facts.MissingStatements), "#/budget/operations"));
        return items;
    }

    /// <summary>The morning summary's line, over the groups switched on; null when nothing waits.</summary>
    public static string? MorningLine(IReadOnlyList<PendingItem> items, IReadOnlySet<string> groupsOn)
    {
        var count = items.Count(i => groupsOn.Contains(i.Group));
        return count switch { 0 => null, 1 => "1 chose à traiter", _ => $"{count} choses à traiter" };
    }
}
