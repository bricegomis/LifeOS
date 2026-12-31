namespace LifeOS.Domain.Households;

/// <summary>
/// The domains an account may switch off (ADR 0044). An account stores what it switched off, so a new
/// domain is on by default.
/// </summary>
public static class Usages
{
    public const string Planning = "planning";
    public const string Tasks = "tasks";
    public const string Notes = "notes";
    public const string Budget = "budget";
    public const string Food = "food";
    public const string Sport = "sport";
    public const string Health = "health";
    public const string Reading = "reading";
    public const string Screen = "screen";
    public const string Games = "games";
    public const string VideoGames = "video-games";

    public static readonly IReadOnlyList<string> All = [Planning, Tasks, Notes, Budget, Food, Sport, Health, Reading, Screen, Games, VideoGames];

    /// <summary>What is really off: the planner holds meals, sessions and tasks, so it goes once these three are off.</summary>
    public static IReadOnlySet<string> Effective(IEnumerable<string> disabled)
    {
        var off = disabled.ToHashSet(StringComparer.Ordinal);
        if (off.Contains(Food) && off.Contains(Sport) && off.Contains(Tasks)) off.Add(Planning);
        return off;
    }
}
