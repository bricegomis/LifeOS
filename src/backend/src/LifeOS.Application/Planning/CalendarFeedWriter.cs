using System.Globalization;
using System.Text;

namespace LifeOS.Application.Planning;

/// <summary>An event of the calendar feed (ADR 0037); times are instants, written in UTC.</summary>
public sealed record CalendarEvent(string Uid, DateTimeOffset Start, DateTimeOffset End, string Summary, string? Description = null,
    string? Location = null, string? Url = null);

/// <summary>
/// Writes the planner's calendar feed as iCalendar (RFC 5545): a published, read-only calendar without alarms. Times are in
/// UTC, so no time zone block is needed; text is escaped and lines are folded at 75 octets.
/// </summary>
public static class CalendarFeedWriter
{
    public const string CalendarName = "LifeOS — Semainier";

    public static string Write(IEnumerable<CalendarEvent> events, DateTimeOffset now)
    {
        var text = new StringBuilder();
        Line(text, "BEGIN:VCALENDAR");
        Line(text, "VERSION:2.0");
        Line(text, "PRODID:-//LifeOS//Semainier//FR");
        Line(text, "CALSCALE:GREGORIAN");
        Line(text, "METHOD:PUBLISH");
        Line(text, "X-WR-CALNAME:" + Escape(CalendarName));
        // Hints only: Outlook and Google read the feed at their own pace.
        Line(text, "REFRESH-INTERVAL;VALUE=DURATION:PT1H");
        Line(text, "X-PUBLISHED-TTL:PT1H");
        var stamp = Utc(now);
        foreach (var e in events)
        {
            Line(text, "BEGIN:VEVENT");
            Line(text, "UID:" + Escape(e.Uid));
            Line(text, "DTSTAMP:" + stamp);
            Line(text, "DTSTART:" + Utc(e.Start));
            Line(text, "DTEND:" + Utc(e.End));
            Line(text, "SUMMARY:" + Escape(e.Summary));
            if (!string.IsNullOrWhiteSpace(e.Location)) Line(text, "LOCATION:" + Escape(e.Location));
            if (!string.IsNullOrWhiteSpace(e.Description)) Line(text, "DESCRIPTION:" + Escape(e.Description));
            if (!string.IsNullOrWhiteSpace(e.Url)) Line(text, "URL:" + e.Url);
            Line(text, "END:VEVENT");
        }
        Line(text, "END:VCALENDAR");
        return text.ToString();
    }

    /// <summary>TEXT value escaping: backslash, semicolon, comma and line breaks.</summary>
    public static string Escape(string value) => value
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
        .Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\\n");

    private static string Utc(DateTimeOffset instant) => instant.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>Appends a content line folded at 75 octets (a continuation starts with one space), never inside a UTF-8 character.</summary>
    private static void Line(StringBuilder text, string line)
    {
        const int limit = 75;
        var octets = 0;
        var i = 0;
        while (i < line.Length)
        {
            var length = char.IsSurrogatePair(line, i) ? 2 : 1;
            var size = Encoding.UTF8.GetByteCount(line.AsSpan(i, length));
            if (octets + size > limit)
            {
                text.Append("\r\n ");
                octets = 1;
            }
            text.Append(line, i, length);
            octets += size;
            i += length;
        }
        text.Append("\r\n");
    }
}
