using LifeOS.Domain.Common;

namespace LifeOS.Domain.Screen;

/// <summary>An episode given by the assistant or the user: its number in the season, an optional title and air day.</summary>
public sealed record EpisodeInfo(int Number, string? Title, DateOnly? AiredOn);

/// <summary>One episode of a series: season and number, optional title and air day.</summary>
public sealed class ScreenEpisode
{
    public const int MaxTitleLength = 200;

    public Guid Id { get; private set; }
    public int Season { get; private set; }
    public int Number { get; private set; }
    public string? Title { get; private set; }
    public DateOnly? AiredOn { get; private set; }

    private ScreenEpisode() { }

    internal ScreenEpisode(Guid id, int season, int number, string? title, DateOnly? airedOn)
    {
        Id = id;
        Season = season;
        Number = number;
        Update(title, airedOn);
    }

    internal void Update(string? title, DateOnly? airedOn)
    {
        Title = ScreenTitle.Clean(title, MaxTitleLength, "Titre de l'épisode");
        AiredOn = airedOn;
    }
}
