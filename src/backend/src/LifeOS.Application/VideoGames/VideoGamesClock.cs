using LifeOS.Application.Common;

namespace LifeOS.Application.VideoGames;

/// <summary>Days of the video games library are those of Europe/Paris (ADR 0042), whatever the server's time zone.</summary>
public static class VideoGamesClock
{
    public static DateOnly Today(TimeProvider clock) => ParisTime.Today(clock);
}
