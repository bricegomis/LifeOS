using System.Net;
using System.Text;
using System.Text.Json;
using LifeOS.Application.Planning;
using LifeOS.Infrastructure.Planning;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0038: Microsoft's device code sign-in and the Graph calls of the Outlook sync, as sent and read. No network.</summary>
public sealed class OutlookGraphClientTests
{
    private sealed record Asked(HttpMethod Method, Uri Uri, string? Authorization, string Body);

    private sealed class FakeMicrosoft(Func<Asked, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<Asked> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var asked = new Asked(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(),
                request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            Requests.Add(asked);
            var (status, body) = answer(asked);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static (OutlookGraphClient Client, FakeMicrosoft Site) Client(Func<Asked, (HttpStatusCode, string)> answer, string? clientId = "app-id")
    {
        var site = new FakeMicrosoft(answer);
        return (new OutlookGraphClient(new HttpClient(site), Options.Create(new OutlookOptions { ClientId = clientId })), site);
    }

    /// <summary>An unsigned ID token carrying the account's name, as Microsoft sends it with the tokens.</summary>
    private static string IdToken(string account)
    {
        static string Part(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{Part("""{"alg":"none"}""")}.{Part($$"""{"preferred_username":"{{account}}"}""")}.sig";
    }

    [Fact]
    public async Task Without_an_application_id_the_sync_is_off()
    {
        var (client, _) = Client(_ => (HttpStatusCode.OK, "{}"), clientId: " ");
        Assert.False(client.Enabled);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.StartSignInAsync(CancellationToken.None));
    }

    [Fact]
    public async Task A_device_code_sign_in_waits_then_gives_the_tokens_and_the_account()
    {
        var approved = false;
        var (client, site) = Client(asked => asked.Uri.AbsolutePath.EndsWith("/devicecode")
            ? (HttpStatusCode.OK, """{"device_code":"DC","user_code":"K7QM-4TZP","verification_uri":"https://www.microsoft.com/link","expires_in":900,"interval":5}""")
            : approved
                ? (HttpStatusCode.OK, $$"""{"access_token":"AT","expires_in":3600,"refresh_token":"RT","id_token":"{{IdToken("moi@outlook.com")}}"}""")
                : (HttpStatusCode.BadRequest, """{"error":"authorization_pending","error_description":"AADSTS70016: pending\r\nTrace ID: x"}"""));

        var code = await client.StartSignInAsync(CancellationToken.None);
        Assert.Equal(("DC", "K7QM-4TZP", "https://www.microsoft.com/link", 900, 5),
            (code.DeviceCode, code.UserCode, code.VerificationUri, code.ExpiresInSeconds, code.IntervalSeconds));
        Assert.Equal("https://login.microsoftonline.com/consumers/oauth2/v2.0/devicecode", site.Requests[0].Uri.ToString());
        Assert.Contains("client_id=app-id", site.Requests[0].Body);
        Assert.Contains("scope=Calendars.ReadWrite+offline_access+openid+profile", site.Requests[0].Body);

        Assert.Equal(OutlookSignInResult.Waiting, (await client.PollSignInAsync("DC", CancellationToken.None)).Status);
        approved = true;
        var done = await client.PollSignInAsync("DC", CancellationToken.None);
        Assert.Equal(OutlookSignInResult.Approved, done.Status);
        Assert.Equal(("AT", "RT", "moi@outlook.com"), (done.Tokens!.AccessToken, done.Tokens.RefreshToken, done.Tokens.Account));
        Assert.Contains("grant_type=urn%3Aietf%3Aparams%3Aoauth%3Agrant-type%3Adevice_code", site.Requests[^1].Body);
    }

    [Fact]
    public async Task A_refused_or_expired_code_ends_the_sign_in_and_a_refused_token_asks_to_reconnect()
    {
        var (client, _) = Client(asked => asked.Body.Contains("refresh_token=")
            ? (HttpStatusCode.BadRequest, """{"error":"invalid_grant","error_description":"AADSTS70000: revoked"}""")
            : (HttpStatusCode.BadRequest, """{"error":"expired_token"}"""));
        var over = await client.PollSignInAsync("DC", CancellationToken.None);
        Assert.Equal(OutlookSignInResult.Over, over.Status);
        var refused = await Assert.ThrowsAsync<OutlookAuthorizationException>(() => client.RenewAsync("old", CancellationToken.None));
        Assert.Contains("AADSTS70000", refused.Message);

        var (down, _) = Client(_ => (HttpStatusCode.ServiceUnavailable, ""));
        await Assert.ThrowsAsync<HttpRequestException>(() => down.RenewAsync("old", CancellationToken.None));
    }

    [Fact]
    public async Task Graph_gets_a_calendar_and_events_without_reminder_in_utc()
    {
        var (client, site) = Client(asked => (asked.Method.Method, asked.Uri.AbsolutePath) switch
        {
            ("POST", "/v1.0/me/calendars") when asked.Body.Contains("\"LifeOS\"") => (HttpStatusCode.Conflict, """{"error":{"code":"ErrorFolderExists"}}"""),
            ("POST", "/v1.0/me/calendars") => (HttpStatusCode.Created, """{"id":"CAL2"}"""),
            ("POST", "/v1.0/me/calendars/CAL2/events") => (HttpStatusCode.Created, """{"id":"EV1"}"""),
            ("POST", _) => (HttpStatusCode.NotFound, """{"error":{"code":"ErrorItemNotFound"}}"""),
            ("PATCH", "/v1.0/me/events/EV1") => (HttpStatusCode.OK, """{"id":"EV1"}"""),
            ("PATCH", _) => (HttpStatusCode.NotFound, """{"error":{"code":"ErrorItemNotFound"}}"""),
            ("DELETE", _) => (HttpStatusCode.NotFound, ""),
            _ => (HttpStatusCode.TooManyRequests, """{"error":{"code":"TooManyRequests","message":"Slow down"}}"""),
        });
        Assert.Null(await client.CreateCalendarAsync("AT", "LifeOS", CancellationToken.None));
        Assert.Equal("CAL2", await client.CreateCalendarAsync("AT", "LifeOS (2)", CancellationToken.None));
        Assert.Equal("Bearer AT", site.Requests[0].Authorization);

        var start = new DateTimeOffset(2026, 12, 15, 18, 30, 0, TimeSpan.FromHours(1));
        var dinner = new OutlookEventContent("Dîner — Lasagnes", start, start.AddHours(1), "Lieu : Maison", null);
        Assert.Equal("EV1", await client.CreateEventAsync("AT", "CAL2", dinner, CancellationToken.None));
        using var sent = JsonDocument.Parse(site.Requests[^1].Body);
        var e = sent.RootElement;
        Assert.Equal("Dîner — Lasagnes", e.GetProperty("subject").GetString());
        Assert.Equal("text", e.GetProperty("body").GetProperty("contentType").GetString());
        Assert.Equal("2026-12-15T17:30:00", e.GetProperty("start").GetProperty("dateTime").GetString());
        Assert.Equal("UTC", e.GetProperty("start").GetProperty("timeZone").GetString());
        Assert.Equal("", e.GetProperty("location").GetProperty("displayName").GetString());
        Assert.False(e.GetProperty("isReminderOn").GetBoolean());
        Assert.Equal("free", e.GetProperty("showAs").GetString());

        Assert.True(await client.UpdateEventAsync("AT", "EV1", dinner, CancellationToken.None));
        Assert.False(await client.UpdateEventAsync("AT", "GONE", dinner, CancellationToken.None));
        await client.DeleteEventAsync("AT", "GONE", CancellationToken.None);
        await Assert.ThrowsAsync<OutlookCalendarMissingException>(() => client.CreateEventAsync("AT", "OLD", dinner, CancellationToken.None));
    }

    [Fact]
    public async Task An_expired_access_token_asks_for_a_new_one_and_throttling_is_an_ordinary_failure()
    {
        var (expired, _) = Client(_ => (HttpStatusCode.Unauthorized, """{"error":{"code":"InvalidAuthenticationToken"}}"""));
        await Assert.ThrowsAsync<OutlookAuthorizationException>(() => expired.DeleteEventAsync("AT", "EV1", CancellationToken.None));
        var (busy, _) = Client(_ => (HttpStatusCode.TooManyRequests, """{"error":{"code":"TooManyRequests","message":"Slow down"}}"""));
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => busy.DeleteEventAsync("AT", "EV1", CancellationToken.None));
        Assert.Contains("TooManyRequests", failure.Message);
    }
}
