using System.Net;
using System.Text;
using LifeOS.Infrastructure.Notes;
using Microsoft.Extensions.Logging.Abstractions;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0046: the title of a linked page, never at the price of the server's own network. No database needed.</summary>
public sealed class LinkTitleClientTests
{
    private sealed class FakeWeb(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static HttpResponseMessage Page(byte[] body, string type) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) { Headers = { { "Content-Type", type } } } };

    private static async Task<string?> ReadAsync(FakeWeb web, string link = "https://example.com/a")
    {
        using var client = new LinkTitleClient(web, NullLogger<LinkTitleClient>.Instance);
        return await client.ReadAsync(new Uri(link), CancellationToken.None);
    }

    [Theory]
    [InlineData("https://localhost/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://10.0.0.5/")]
    [InlineData("http://192.168.1.10/")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    public async Task Local_and_private_addresses_are_refused(string link)
    {
        using var client = new LinkTitleClient(NullLogger<LinkTitleClient>.Instance);
        Assert.Null(await client.ReadAsync(new Uri(link), CancellationToken.None));
    }

    [Theory]
    [InlineData("ftp://example.com/a")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://user:secret@example.com/")]
    [InlineData("http://example.com:8080/")]
    public async Task Other_addresses_are_never_called(string link)
    {
        var web = new FakeWeb(_ => Page("<title>Non</title>"u8.ToArray(), "text/html"));
        Assert.Null(await ReadAsync(web, link));
        Assert.Empty(web.Requests);
    }

    [Fact]
    public async Task An_http_link_is_read_in_https_without_cookie_nor_identity()
    {
        var web = new FakeWeb(_ => Page("<html><head><TITLE data-x>\n Un &amp; deux \n</TITLE>"u8.ToArray(), "text/html; charset=utf-8"));
        Assert.Equal("Un & deux", await ReadAsync(web, "http://example.com/a"));
        var request = Assert.Single(web.Requests);
        Assert.Equal("https://example.com/a", request.RequestUri!.AbsoluteUri);
        Assert.False(request.Headers.Contains("Cookie") || request.Headers.Contains("Authorization") || request.Headers.Contains("Referer"));
    }

    [Fact]
    public async Task The_page_title_is_read_whatever_its_encoding_or_its_tag()
    {
        Assert.Equal("Été", await ReadAsync(new(_ => Page(Encoding.Latin1.GetBytes("<meta charset=\"iso-8859-1\"><title>Été</title>"), "text/html"))));
        Assert.Equal("L'été", await ReadAsync(new(_ => Page("<title></title><meta property=\"og:title\" content=\"L'été\"/>"u8.ToArray(), "text/html"))));
    }

    [Fact]
    public async Task No_title_from_a_file_an_error_or_a_page_without_one()
    {
        Assert.Null(await ReadAsync(new(_ => Page("%PDF-<title>x</title>"u8.ToArray(), "application/pdf"))));
        Assert.Null(await ReadAsync(new(_ => new(HttpStatusCode.NotFound) { Content = new StringContent("<title>404</title>", Encoding.UTF8, "text/html") })));
        Assert.Null(await ReadAsync(new(_ => Page("<p>rien</p>"u8.ToArray(), "text/html"))));
        Assert.Null(await ReadAsync(new(_ => throw new HttpRequestException("down"))));
    }

    [Fact]
    public async Task Only_the_first_megabyte_is_read()
    {
        var body = new byte[LinkTitleClient.MaxBytes + 100];
        Array.Fill(body, (byte)' ');
        "<title>Trop loin</title>"u8.CopyTo(body.AsSpan(LinkTitleClient.MaxBytes));
        Assert.Null(await ReadAsync(new(_ => Page(body, "text/html"))));
    }

    [Theory]
    [InlineData("https://youtu.be/abc")]
    [InlineData("https://www.youtube.com/watch?v=abc")]
    public async Task A_video_asks_its_title_to_youtube(string link)
    {
        var web = new FakeWeb(_ => Page("{\"title\":\"Tailler un pommier\"}"u8.ToArray(), "application/json"));
        Assert.Equal("Tailler un pommier", await ReadAsync(web, link));
        Assert.Equal("/oembed", web.Requests[0].RequestUri!.AbsolutePath);
    }
}
