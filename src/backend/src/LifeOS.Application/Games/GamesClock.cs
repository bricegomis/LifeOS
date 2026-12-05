using LifeOS.Application.Common;

namespace LifeOS.Application.Games;

/// <summary>Days of the board games library are those of Europe/Paris (ADR 0029), whatever the server's time zone.</summary>
public static class GamesClock
{
    public static DateOnly Today(TimeProvider clock) => ParisTime.Today(clock);
}
