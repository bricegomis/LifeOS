using LifeOS.Application.Common;

namespace LifeOS.Application.Planning;

/// <summary>Days of the planner are those of Europe/Paris (ADR 0035), whatever the server's time zone.</summary>
public static class PlanningClock
{
    public static DateOnly Today(TimeProvider clock) => ParisTime.Today(clock);
}
