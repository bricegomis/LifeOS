using LifeOS.Application.Common;

namespace LifeOS.Application.Screen;

/// <summary>Viewing days are those of Europe/Paris (ADR 0025), whatever the server's time zone.</summary>
public static class ScreenClock
{
    public static DateOnly Today(TimeProvider clock) => ParisTime.Today(clock);
}
