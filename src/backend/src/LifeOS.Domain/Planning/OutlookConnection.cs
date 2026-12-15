using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>
/// The household's link to an Outlook.com calendar (ADR 0038): the account signed in with a device code, its refresh token
/// (encrypted by the API before it reaches this entity), the « LifeOS » calendar the API created there, and how the last
/// passes went. One per household. A sign-in in progress keeps Microsoft's device code until it is approved, refused or
/// expired; signing in again while connected keeps the calendar and what was written in it.
/// </summary>
public sealed class OutlookConnection : Entity
{
    public const int AccountMaxLength = 320;
    public const int CalendarNameMaxLength = 100;
    public const int ErrorMaxLength = 500;

    public Guid HouseholdId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The Microsoft account, as Microsoft names it (usually its address); null before the first sign-in.</summary>
    public string? Account { get; private set; }
    /// <summary>Microsoft's refresh token, encrypted by the API; null before the first sign-in.</summary>
    public string? ProtectedRefreshToken { get; private set; }
    /// <summary>Graph's id of the calendar the API created; null until created (or after it was found deleted).</summary>
    public string? CalendarId { get; private set; }
    public string? CalendarName { get; private set; }

    /// <summary>The last pass that went through, with or without changes to send.</summary>
    public DateTimeOffset? LastCheckedAt { get; private set; }
    /// <summary>The last pass that sent at least one change to Outlook.</summary>
    public DateTimeOffset? LastSentAt { get; private set; }
    /// <summary>Since when the passes fail; null while they go through.</summary>
    public DateTimeOffset? FailingSince { get; private set; }
    public string? LastError { get; private set; }
    /// <summary>Microsoft refused the token (password changed, access removed): no pass is tried until a new sign-in.</summary>
    public bool NeedsReconnect { get; private set; }

    /// <summary>The sign-in in progress (device code flow); all null when none.</summary>
    public string? SignInDeviceCode { get; private set; }
    public string? SignInUserCode { get; private set; }
    public string? SignInUri { get; private set; }
    public DateTimeOffset? SignInExpiresAt { get; private set; }
    public int SignInIntervalSeconds { get; private set; }

    private OutlookConnection() { }

    public static OutlookConnection Create(Guid householdId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        return new OutlookConnection { Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = now };
    }

    public bool IsConnected => ProtectedRefreshToken is not null;

    public bool SignInPending(DateTimeOffset now) => SignInDeviceCode is not null && SignInExpiresAt > now;

    public void StartSignIn(string deviceCode, string userCode, string uri, DateTimeOffset expiresAt, int intervalSeconds)
    {
        SignInDeviceCode = Required(deviceCode, "Code de Microsoft");
        SignInUserCode = Required(userCode, "Code à saisir");
        SignInUri = Required(uri, "Adresse de Microsoft");
        SignInExpiresAt = expiresAt;
        SignInIntervalSeconds = Math.Clamp(intervalSeconds, 1, 60);
    }

    public void CancelSignIn()
    {
        SignInDeviceCode = SignInUserCode = SignInUri = null;
        SignInExpiresAt = null;
        SignInIntervalSeconds = 0;
    }

    /// <summary>The sign-in was approved: a new token, the reconnection cleared. The calendar, if any, is kept.</summary>
    public void SignedIn(string? account, string protectedRefreshToken)
    {
        Account = Trim(account, AccountMaxLength) ?? Account;
        ProtectedRefreshToken = Required(protectedRefreshToken, "Jeton");
        NeedsReconnect = false;
        FailingSince = null;
        LastError = null;
        CancelSignIn();
    }

    /// <summary>Microsoft gave a new refresh token for the old one (it does at every use).</summary>
    public void TokenRenewed(string protectedRefreshToken) => ProtectedRefreshToken = Required(protectedRefreshToken, "Jeton");

    public void CalendarCreated(string calendarId, string name)
    {
        CalendarId = Required(calendarId, "Calendrier");
        CalendarName = Trim(name, CalendarNameMaxLength);
    }

    /// <summary>The calendar is gone from Outlook (deleted by hand): the next pass creates a new one.</summary>
    public void CalendarLost()
    {
        CalendarId = null;
        CalendarName = null;
    }

    public void Checked(DateTimeOffset now, bool sent)
    {
        LastCheckedAt = now;
        if (sent) LastSentAt = now;
        FailingSince = null;
        LastError = null;
    }

    public void Failed(DateTimeOffset now, string error, bool needsReconnect)
    {
        FailingSince ??= now;
        LastError = Trim(error, ErrorMaxLength);
        if (needsReconnect) NeedsReconnect = true;
    }

    private static string Required(string value, string label) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"{label} obligatoire.") : value;

    private static string? Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var t && t.Length > max ? t[..max] : value.Trim();
}

/// <summary>
/// An event the API wrote in the household's Outlook calendar (ADR 0038): the planner's id of the meal or session (the feed's
/// UID), Graph's id of the event, its start and the fingerprint of what was written, to send only what changed.
/// </summary>
public sealed class OutlookEvent : Entity
{
    public const int KeyMaxLength = 100;
    public const int EventIdMaxLength = 400;
    public const int FingerprintLength = 64;

    public Guid HouseholdId { get; private set; }
    public string Key { get; private set; } = "";
    public string EventId { get; private set; } = "";
    public DateTimeOffset StartsAt { get; private set; }
    public string Fingerprint { get; private set; } = "";

    private OutlookEvent() { }

    public static OutlookEvent Create(Guid householdId, string key, string eventId, DateTimeOffset startsAt, string fingerprint) =>
        new() { Id = Guid.NewGuid(), HouseholdId = householdId, Key = key, EventId = eventId, StartsAt = startsAt, Fingerprint = fingerprint };

    public void Written(string eventId, DateTimeOffset startsAt, string fingerprint)
    {
        EventId = eventId;
        StartsAt = startsAt;
        Fingerprint = fingerprint;
    }
}
