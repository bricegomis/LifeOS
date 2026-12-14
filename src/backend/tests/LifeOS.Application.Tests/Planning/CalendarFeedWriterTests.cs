using System.Text;
using LifeOS.Application.Planning;

namespace LifeOS.Application.Tests.Planning;

public sealed class CalendarFeedWriterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Events_are_written_in_utc_with_escaped_text_and_no_alarm()
    {
        var start = new DateTimeOffset(2026, 12, 15, 18, 30, 0, TimeSpan.FromHours(1));
        var ics = CalendarFeedWriter.Write([new CalendarEvent("meal-1@lifeos", start, start.AddHours(1), "Dîner — Pâtes, salade; pain",
            "Lieu : Maison\nNote : a\\b", "Maison", "https://lifeos.example/#/planning?date=2026-12-15")], Now);

        Assert.StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.Contains("METHOD:PUBLISH\r\n", ics);
        Assert.Contains("DTSTAMP:20261214T090000Z\r\n", ics);
        Assert.Contains("DTSTART:20261215T173000Z\r\n", ics);
        Assert.Contains("DTEND:20261215T183000Z\r\n", ics);
        Assert.Contains("SUMMARY:Dîner — Pâtes\\, salade\\; pain\r\n", ics);
        Assert.Contains("DESCRIPTION:Lieu : Maison\\nNote : a\\\\b\r\n", ics);
        Assert.Contains("URL:https://lifeos.example/#/planning?date=2026-12-15\r\n", ics);
        Assert.DoesNotContain("VALARM", ics);
    }

    [Fact]
    public void Long_lines_are_folded_at_75_octets_without_splitting_a_character()
    {
        var start = new DateTimeOffset(2026, 12, 15, 7, 0, 0, TimeSpan.Zero);
        var description = string.Concat(Enumerable.Repeat("Préparation à l’avance — étape ", 12));
        var ics = CalendarFeedWriter.Write([new CalendarEvent("s@lifeos", start, start.AddMinutes(45), "Course", description)], Now);

        var lines = ics.Split("\r\n");
        Assert.All(lines, line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, line));
        Assert.Contains(lines, line => line.StartsWith(' '));
        Assert.Contains("DESCRIPTION:" + description + "\r\n", ics.Replace("\r\n ", ""));
    }
}
