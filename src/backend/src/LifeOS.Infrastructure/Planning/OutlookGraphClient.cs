using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LifeOS.Application.Planning;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Planning;

/// <summary>
/// The Microsoft application the planner's Outlook sync signs in with (ADR 0038): its public id (no secret), personal accounts
/// only. Without an id the sync is off.
/// </summary>
public sealed class OutlookOptions
{
    public const string Section = "Outlook";

    public string? ClientId { get; set; }
    public string AuthorityUrl { get; set; } = "https://login.microsoftonline.com/consumers/oauth2/v2.0/";
    public string GraphUrl { get; set; } = "https://graph.microsoft.com/v1.0/";
    /// <summary>Delegated rights: write the calendars, keep a refresh token, know the account's name.</summary>
    public string Scopes { get; set; } = "Calendars.ReadWrite offline_access openid profile";
}

/// <summary>
/// Microsoft's device code sign-in and the few Graph calls of the Outlook sync (ADR 0038), on plain HTTP: no Microsoft SDK.
/// Events are written in UTC, as text, without reminder and shown as free.
/// </summary>
public sealed class OutlookGraphClient(HttpClient http, IOptions<OutlookOptions> options) : IOutlookCalendar
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private OutlookOptions O => options.Value;

    public bool Enabled => !string.IsNullOrWhiteSpace(O.ClientId);

    public async Task<OutlookDeviceCode> StartSignInAsync(CancellationToken ct)
    {
        using var response = await http.PostAsync(Authority("devicecode"),
            Form(("client_id", ClientId()), ("scope", O.Scopes)), ct);
        var body = await ReadJsonAsync(response, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Microsoft refuse la connexion : {Error(body)}");
        return new OutlookDeviceCode(Text(body, "device_code"), Text(body, "user_code"), Text(body, "verification_uri"),
            Int(body, "expires_in", 900), Int(body, "interval", 5));
    }

    public async Task<OutlookSignInResult> PollSignInAsync(string deviceCode, CancellationToken ct)
    {
        using var response = await http.PostAsync(Authority("token"), Form(("client_id", ClientId()),
            ("grant_type", "urn:ietf:params:oauth:grant-type:device_code"), ("device_code", deviceCode)), ct);
        var body = await ReadJsonAsync(response, ct);
        if (response.IsSuccessStatusCode) return new OutlookSignInResult(OutlookSignInResult.Approved, Tokens(body));
        return ErrorCode(body) switch
        {
            "authorization_pending" or "slow_down" => new OutlookSignInResult(OutlookSignInResult.Waiting),
            "authorization_declined" or "expired_token" or "bad_verification_code" or "access_denied" or "invalid_grant"
                => new OutlookSignInResult(OutlookSignInResult.Over, Error: Error(body)),
            _ => throw new HttpRequestException($"Microsoft ne répond pas à la connexion : {Error(body)}"),
        };
    }

    public async Task<OutlookTokens> RenewAsync(string refreshToken, CancellationToken ct)
    {
        using var response = await http.PostAsync(Authority("token"), Form(("client_id", ClientId()), ("grant_type", "refresh_token"),
            ("refresh_token", refreshToken), ("scope", O.Scopes)), ct);
        var body = await ReadJsonAsync(response, ct);
        if (response.IsSuccessStatusCode) return Tokens(body);
        if (ErrorCode(body) is "invalid_grant" or "interaction_required" or "unauthorized_client" or "invalid_client")
            throw new OutlookAuthorizationException($"Microsoft refuse l'accès : {Error(body)}");
        throw new HttpRequestException($"Microsoft ne renouvelle pas l'accès : {Error(body)}");
    }

    public async Task<string?> CreateCalendarAsync(string accessToken, string name, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, "me/calendars", accessToken, new { name }, ct);
        if (response.StatusCode == HttpStatusCode.Conflict) return null;
        return Text(await SuccessJsonAsync(response, "créer le calendrier", ct), "id");
    }

    public async Task<string> CreateEventAsync(string accessToken, string calendarId, OutlookEventContent content, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Post, $"me/calendars/{Uri.EscapeDataString(calendarId)}/events", accessToken,
            Event(content), ct);
        if (response.StatusCode == HttpStatusCode.NotFound) throw new OutlookCalendarMissingException();
        return Text(await SuccessJsonAsync(response, "créer un événement", ct), "id");
    }

    public async Task<bool> UpdateEventAsync(string accessToken, string eventId, OutlookEventContent content, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Patch, $"me/events/{Uri.EscapeDataString(eventId)}", accessToken, Event(content), ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        await SuccessJsonAsync(response, "modifier un événement", ct);
        return true;
    }

    public async Task DeleteEventAsync(string accessToken, string eventId, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"me/events/{Uri.EscapeDataString(eventId)}", accessToken, null, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return;
        await SuccessJsonAsync(response, "supprimer un événement", ct);
    }

    /// <summary>The event as Graph receives it; an empty location clears a former one.</summary>
    public static object Event(OutlookEventContent c) => new
    {
        subject = c.Subject,
        body = new { contentType = "text", content = c.Body ?? "" },
        start = new { dateTime = Utc(c.Start), timeZone = "UTC" },
        end = new { dateTime = Utc(c.End), timeZone = "UTC" },
        location = new { displayName = c.Location ?? "" },
        isReminderOn = false,
        showAs = "free",
    };

    /// <summary>The account's name in the ID token Microsoft returns with the tokens (read, not checked: it comes straight from Microsoft over TLS).</summary>
    public static string? AccountOf(string? idToken)
    {
        var parts = idToken?.Split('.');
        if (parts is not { Length: 3 }) return null;
        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var claims = JsonDocument.Parse(Convert.FromBase64String(payload));
            foreach (var name in new[] { "preferred_username", "email", "name" })
                if (claims.RootElement.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text) return text;
        }
        catch (FormatException) { }
        catch (JsonException) { }
        return null;
    }

    private static string Utc(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    private string ClientId() => Enabled ? O.ClientId!.Trim() : throw new InvalidOperationException("La synchro Outlook n'est pas configurée.");

    private Uri Authority(string path) => new(new Uri(O.AuthorityUrl), path);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string accessToken, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(new Uri(O.GraphUrl), path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new OutlookAuthorizationException("Microsoft refuse le jeton d'accès.");
        }
        return response;
    }

    private static async Task<JsonElement> SuccessJsonAsync(HttpResponseMessage response, string action, CancellationToken ct)
    {
        var body = await ReadJsonAsync(response, ct);
        if (response.IsSuccessStatusCode) return body;
        var retry = response.Headers.RetryAfter?.Delta is { } delay ? $" (réessayer dans {(int)delay.TotalSeconds} s)" : "";
        throw new HttpRequestException($"Outlook n'a pas pu {action} : {(int)response.StatusCode} {Error(body)}{retry}", null, response.StatusCode);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(text)) return default;
        try { return JsonDocument.Parse(text).RootElement.Clone(); }
        catch (JsonException) { return default; }
    }

    private static OutlookTokens Tokens(JsonElement body) =>
        new(Text(body, "access_token"), DateTimeOffset.UtcNow.AddSeconds(Int(body, "expires_in", 3600)), Text(body, "refresh_token"),
            AccountOf(body.TryGetProperty("id_token", out var id) ? id.GetString() : null));

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));

    private static string? ErrorCode(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    /// <summary>A short readable error: OAuth's description, or Graph's code and message.</summary>
    private static string Error(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) return "réponse vide";
        if (body.TryGetProperty("error", out var e))
        {
            if (e.ValueKind == JsonValueKind.Object)
                return $"{(e.TryGetProperty("code", out var c) ? c.GetString() : "")} {(e.TryGetProperty("message", out var m) ? m.GetString() : "")}".Trim();
            var description = body.TryGetProperty("error_description", out var d) ? d.GetString() : null;
            // Microsoft's descriptions carry trace lines after the first one.
            return $"{e.GetString()}{(description is null ? "" : " — " + description.Split('\n')[0].Trim())}";
        }
        return "réponse inattendue";
    }

    private static string Text(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text
            ? text
            : throw new HttpRequestException($"Réponse de Microsoft sans « {name} ».");

    private static int Int(JsonElement body, string name, int fallback) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.TryGetInt32(out var n) ? n : fallback;
}
