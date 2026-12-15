using System.Security.Cryptography;
using System.Text;

namespace LifeOS.Application.Planning;

/// <summary>Microsoft's answer when a sign-in starts: the code the user types at <see cref="VerificationUri"/>.</summary>
public sealed record OutlookDeviceCode(string DeviceCode, string UserCode, string VerificationUri, int ExpiresInSeconds, int IntervalSeconds);

/// <summary>Tokens for the account: the access token for Graph, the refresh token that replaces the old one, the account's name.</summary>
public sealed record OutlookTokens(string AccessToken, DateTimeOffset ExpiresAt, string RefreshToken, string? Account);

/// <summary>Where a device code sign-in stands: still waiting, approved (with tokens), or over (refused or expired).</summary>
public sealed record OutlookSignInResult(string Status, OutlookTokens? Tokens = null, string? Error = null)
{
    public const string Waiting = "waiting";
    public const string Approved = "approved";
    public const string Over = "over";
}

/// <summary>What the API writes in Outlook for one meal or session: the feed's event, as Graph receives it.</summary>
public sealed record OutlookEventContent(string Subject, DateTimeOffset Start, DateTimeOffset End, string? Body, string? Location)
{
    public static OutlookEventContent From(CalendarEvent e) => new(e.Summary, e.Start, e.End, e.Description, e.Location);

    /// <summary>SHA-256 of what is written, hex: an event is sent again only when it changes.</summary>
    public string Fingerprint()
    {
        var text = string.Join('\u001f', Subject, Start.ToUniversalTime().ToString("O"), End.ToUniversalTime().ToString("O"), Body ?? "", Location ?? "");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

/// <summary>Microsoft refused the account's token (password changed, access removed): a new sign-in is needed.</summary>
public sealed class OutlookAuthorizationException(string message) : Exception(message);

/// <summary>The calendar the API writes in is gone from Outlook (deleted by hand).</summary>
public sealed class OutlookCalendarMissingException() : Exception("Le calendrier LifeOS n'existe plus dans Outlook.");

/// <summary>
/// Microsoft's sign-in and Graph, as the planner's Outlook sync uses them (ADR 0038): a device code sign-in for a personal
/// account, the token renewed at each use, one calendar created by the API and its events created, replaced and deleted.
/// Any other failure (Microsoft down, throttling) is an ordinary exception: the next pass tries again.
/// </summary>
public interface IOutlookCalendar
{
    /// <summary>False without an application id: the sync is not configured.</summary>
    bool Enabled { get; }

    Task<OutlookDeviceCode> StartSignInAsync(CancellationToken ct);

    Task<OutlookSignInResult> PollSignInAsync(string deviceCode, CancellationToken ct);

    /// <exception cref="OutlookAuthorizationException">The refresh token is refused.</exception>
    Task<OutlookTokens> RenewAsync(string refreshToken, CancellationToken ct);

    /// <summary>Creates a calendar with this name; null when the account already has one so named.</summary>
    Task<string?> CreateCalendarAsync(string accessToken, string name, CancellationToken ct);

    /// <exception cref="OutlookCalendarMissingException">The calendar is gone.</exception>
    Task<string> CreateEventAsync(string accessToken, string calendarId, OutlookEventContent content, CancellationToken ct);

    /// <returns>False when the event is gone from Outlook (deleted by hand).</returns>
    Task<bool> UpdateEventAsync(string accessToken, string eventId, OutlookEventContent content, CancellationToken ct);

    /// <summary>Deletes the event; an event already gone is fine.</summary>
    Task DeleteEventAsync(string accessToken, string eventId, CancellationToken ct);
}
