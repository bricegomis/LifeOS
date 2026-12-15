using LifeOS.Application.Planning;

namespace LifeOS.Application.Tests.Planning;

/// <summary>ADR 0038: an event is sent to Outlook again only when what is written changes.</summary>
public sealed class OutlookEventContentTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 17, 30, 0, TimeSpan.Zero);

    private static OutlookEventContent Dinner(string? body = "Lieu : Maison", string? location = "Maison") =>
        OutlookEventContent.From(new CalendarEvent("meal-1@lifeos", Start, Start.AddHours(1), "Dîner — Lasagnes", body, location));

    [Fact]
    public void The_fingerprint_follows_what_is_written_and_nothing_else()
    {
        var dinner = Dinner();
        Assert.Equal(64, dinner.Fingerprint().Length);
        Assert.Equal(dinner.Fingerprint(), Dinner().Fingerprint());
        // The same instant written in another offset is the same event.
        Assert.Equal(dinner.Fingerprint(), (dinner with { Start = Start.ToOffset(TimeSpan.FromHours(1)) }).Fingerprint());
        Assert.NotEqual(dinner.Fingerprint(), (dinner with { Subject = "Dîner — Gratin" }).Fingerprint());
        Assert.NotEqual(dinner.Fingerprint(), (dinner with { End = Start.AddMinutes(45) }).Fingerprint());
        Assert.NotEqual(dinner.Fingerprint(), Dinner(body: "Lieu : Travail").Fingerprint());
        Assert.NotEqual(dinner.Fingerprint(), Dinner(location: null).Fingerprint());
    }
}
