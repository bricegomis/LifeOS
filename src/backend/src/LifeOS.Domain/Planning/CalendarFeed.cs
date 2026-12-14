using System.Security.Cryptography;
using LifeOS.Domain.Common;

namespace LifeOS.Domain.Planning;

/// <summary>
/// The household's calendar feed (ADR 0037): a secret address an external calendar (Outlook) subscribes to, read-only,
/// anonymous. The token is kept as is so the settings can show it again: it opens nothing the database does not already hold.
/// Regenerating changes it; disabling deletes the row.
/// </summary>
public sealed class CalendarFeed : Entity
{
    public const int TokenLength = 43;

    public Guid HouseholdId { get; private set; }
    public string Token { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>The last time a calendar read the feed (written at most every few minutes).</summary>
    public DateTimeOffset? LastReadAt { get; private set; }

    private CalendarFeed() { }

    public static CalendarFeed Create(Guid householdId, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        return new CalendarFeed { Id = Guid.NewGuid(), HouseholdId = householdId, Token = NewToken(), CreatedAt = now };
    }

    /// <summary>A new address: the old one stops answering at once.</summary>
    public void Regenerate(DateTimeOffset now)
    {
        Token = NewToken();
        CreatedAt = now;
        LastReadAt = null;
    }

    /// <returns>Whether the read time changed (it moves only after <paramref name="every"/>).</returns>
    public bool MarkRead(DateTimeOffset now, TimeSpan every)
    {
        if (LastReadAt is { } last && now - last < every) return false;
        LastReadAt = now;
        return true;
    }

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
