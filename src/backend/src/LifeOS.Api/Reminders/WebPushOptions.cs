namespace LifeOS.Api.Reminders;

/// <summary>
/// VAPID keys signing the Web Push notifications (ADR 0024), configuration section <c>WebPush</c>. Without both keys the
/// notifications are unavailable: devices cannot subscribe and nothing is sent.
/// </summary>
public sealed class WebPushOptions
{
    public const string Section = "WebPush";

    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
    /// <summary>Contact of the sender, given to the push services: a <c>mailto:</c> or an https address.</summary>
    public string Subject { get; set; } = "mailto:admin@localhost";

    public bool Enabled => !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey);
}
