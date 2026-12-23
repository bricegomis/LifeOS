using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LifeOS.Application.Notes;
using LifeOS.Infrastructure.Files;
using Microsoft.Extensions.Logging;

namespace LifeOS.Infrastructure.Notes;

/// <summary>
/// The title of a linked page (ADR 0046): https only (an http link is tried in https), public addresses only at every
/// redirection (<see cref="PublicNetwork"/>), eight seconds, the first megabyte at most, no cookie and no identity. A YouTube
/// link asks YouTube's own oEmbed address, whose pages may first show a consent screen. Any failure gives no title.
/// </summary>
public sealed partial class LinkTitleClient : ILinkTitleSource, IDisposable
{
    public const int MaxBytes = 1024 * 1024;
    private readonly HttpClient _http;
    private readonly ILogger<LinkTitleClient> _logger;

    public LinkTitleClient(ILogger<LinkTitleClient> logger) : this(CreateHandler(), logger) { }

    /// <param name="handler">Replaced by the tests; the application always goes through <see cref="PublicNetwork"/>.</param>
    public LinkTitleClient(HttpMessageHandler handler, ILogger<LinkTitleClient> logger)
    {
        _logger = logger;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; LifeOS/1.0; +link title)");
        _http.DefaultRequestHeaders.Accept.ParseAdd("text/html, application/xhtml+xml;q=0.9, */*;q=0.1");
        _http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("fr, en;q=0.7");
    }

    private static SocketsHttpHandler CreateHandler()
    {
        var handler = PublicNetwork.CreateHandler();
        // The size limit counts what is read once decompressed.
        handler.AutomaticDecompression = DecompressionMethods.All;
        return handler;
    }

    [GeneratedRegex(@"<title\b[^>]*>(?<title>.*?)</title\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, 1000)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"<meta\b[^>]*\bproperty\s*=\s*[""']og:title[""'][^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline, 1000)]
    private static partial Regex OpenGraphTag();

    [GeneratedRegex(@"\bcontent\s*=\s*(?:""(?<text>[^""]*)""|'(?<text>[^']*)')", RegexOptions.IgnoreCase | RegexOptions.Singleline, 1000)]
    private static partial Regex ContentAttribute();

    [GeneratedRegex(@"<meta\b[^>]*\bcharset\s*=\s*[""']?(?<name>[\w-]+)", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex CharsetTag();

    public async Task<string?> ReadAsync(Uri link, CancellationToken ct)
    {
        if (Secure(link) is not { } uri) return null;
        // The timeout covers the whole reading, body included.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var video = IsYouTube(uri.Host);
            using var response = await _http.GetAsync(video ? VideoAddress(uri) : uri, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (!response.IsSuccessStatusCode) return null;
            var type = response.Content.Headers.ContentType;
            if (!video && type?.MediaType is not ("text/html" or "application/xhtml+xml")) return null;
            var bytes = await ReadStartAsync(response, stopAtTitle: !video, limit.Token);
            var title = video ? VideoTitle(bytes) : TitleOf(bytes, type?.CharSet);
            return string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or RegexMatchTimeoutException
            || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // The link may be private: only its host is logged.
            _logger.LogInformation("Titre du lien non lu ({Host}) : {Reason}", uri.Host, e.InnerException?.Message ?? e.Message);
            return null;
        }
    }

    /// <summary>The https address to call, or null when it cannot be one.</summary>
    public static Uri? Secure(Uri link)
    {
        if (!link.IsAbsoluteUri || link.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(link.UserInfo)) return null;
        if (link.Scheme == Uri.UriSchemeHttps) return link;
        return link.IsDefaultPort ? new UriBuilder(link) { Scheme = Uri.UriSchemeHttps, Port = 443 }.Uri : null;
    }

    /// <summary>The title of an HTML page: its <c>title</c>, else its <c>og:title</c>.</summary>
    public static string? TitleOf(byte[] bytes, string? charset)
    {
        var name = charset ?? (CharsetTag().Match(Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 4096))) is { Success: true } tag
            ? tag.Groups["name"].Value : null);
        var html = EncodingOf(name).GetString(bytes);
        if (TitleTag().Match(html) is { Success: true } match && Clean(match.Groups["title"].Value) is { Length: > 0 } title) return title;
        return OpenGraphTag().Match(html) is { Success: true } meta && ContentAttribute().Match(meta.Value) is { Success: true } content
            ? Clean(content.Groups["text"].Value) : null;
    }

    private static string Clean(string text) =>
        string.Join(' ', WebUtility.HtmlDecode(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static Encoding EncodingOf(string? name)
    {
        var clean = name?.Trim('"', '\'', ' ').ToLowerInvariant();
        return clean is "iso-8859-1" or "iso-8859-15" or "windows-1252" or "latin1" ? Encoding.Latin1 : Encoding.UTF8;
    }

    private static bool IsYouTube(string host) =>
        host is "youtu.be" or "youtube.com" || host.EndsWith(".youtube.com", StringComparison.Ordinal);

    private static Uri VideoAddress(Uri video) =>
        new($"https://www.youtube.com/oembed?format=json&url={Uri.EscapeDataString(video.AbsoluteUri)}");

    private static string? VideoTitle(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("title", out var title)
            && title.ValueKind == JsonValueKind.String ? title.GetString() : null;
    }

    private static async Task<byte[]> ReadStartAsync(HttpResponseMessage response, bool stopAtTitle, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while (buffer.Length < MaxBytes && (read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            var from = (int)Math.Max(0, buffer.Length - 8);
            buffer.Write(chunk, 0, (int)Math.Min(read, MaxBytes - buffer.Length));
            if (stopAtTitle && Encoding.Latin1.GetString(buffer.GetBuffer(), from, (int)buffer.Length - from)
                    .Contains("</title", StringComparison.OrdinalIgnoreCase)) break;
        }
        return buffer.ToArray();
    }

    public void Dispose() => _http.Dispose();
}
