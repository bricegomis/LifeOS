using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LifeOS.Application.VideoGames;
using LifeOS.Domain.VideoGames;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.VideoGames;

/// <summary>The Twitch application of IGDB (ADR 0042). Without both values, nothing is looked up.</summary>
public sealed class IgdbOptions
{
    public const string Section = "PublicRatings";

    public string? IgdbClientId { get; set; }
    public string? IgdbClientSecret { get; set; }
    public string IgdbBaseUrl { get; set; } = "https://api.igdb.com/v4/";
    public string IgdbTokenUrl { get; set; } = "https://id.twitch.tv/oauth2/token";
}

/// <summary>
/// Asks IGDB (ADR 0042) with the Twitch client-credentials token, kept in memory until it expires: a search by title keeping the
/// result whose name is exactly the one typed, else the first one; or the game by id or page slug. Throws when IGDB or Twitch
/// does not answer.
/// </summary>
public sealed class IgdbClient(HttpClient http, IOptions<IgdbOptions> options, ILogger<IgdbClient> logger) : IIgdbSource
{
    private const string Fields = "name,slug,url,rating,rating_count,aggregated_rating,first_release_date,summary,cover.image_id," +
        "genres.name,platforms,game_modes.slug,involved_companies.developer,involved_companies.publisher,involved_companies.company.name," +
        "multiplayer_modes.offlinecoop,multiplayer_modes.onlinecoop,multiplayer_modes.offlinemax,multiplayer_modes.onlinemax," +
        "multiplayer_modes.offlinecoopmax,multiplayer_modes.onlinecoopmax";

    private static readonly Dictionary<int, string> PlatformCodes = new()
    {
        [6] = "pc", [3] = "pc", [14] = "pc", [130] = "switch", [167] = "ps5", [48] = "ps4", [169] = "xbox-series", [49] = "xbox-one",
        [34] = "mobile", [39] = "mobile",
    };

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpires;

    private IgdbOptions O => options.Value;

    public bool Enabled => !string.IsNullOrWhiteSpace(O.IgdbClientId) && !string.IsNullOrWhiteSpace(O.IgdbClientSecret);

    public async Task<IgdbAnswer> LookupAsync(IgdbQuery query, CancellationToken ct)
    {
        if (!Enabled) throw new InvalidOperationException("IGDB n'est pas configuré.");
        string body;
        if (query.IgdbId is { } id) body = $"fields {Fields}; where id = {id.ToString(CultureInfo.InvariantCulture)}; limit 1;";
        else if (!string.IsNullOrWhiteSpace(query.Slug)) body = $"fields {Fields}; where slug = \"{Escape(query.Slug.Trim().ToLowerInvariant())}\"; limit 1;";
        else body = $"search \"{Escape(query.Title)}\"; fields {Fields}; where version_parent = null; limit 10;";
        using var document = await PostAsync("games", body, ct);
        var games = document.RootElement.ValueKind == JsonValueKind.Array ? document.RootElement.EnumerateArray().ToList() : [];
        if (games.Count == 0) return new IgdbAnswer(IgdbFacts.NotFound, null);
        var wanted = Normalize(query.Title);
        var chosen = query.IgdbId is not null || query.Slug is not null
            ? games[0]
            : games.FirstOrDefault(g => Str(g, "name") is { } n && Normalize(n) == wanted) is { ValueKind: JsonValueKind.Object } exact ? exact : games[0];
        return Read(chosen);
    }

    /// <summary>Reads one game object of IGDB's answer.</summary>
    public static IgdbAnswer Read(JsonElement game)
    {
        var id = Int(game, "id");
        if (id is null or < 1) return new IgdbAnswer(IgdbFacts.NotFound, null);
        var companies = Array(game, "involved_companies").ToList();
        string? Company(string role) => companies.Where(c => c.TryGetProperty(role, out var flag) && flag.ValueKind == JsonValueKind.True)
            .Select(c => c.TryGetProperty("company", out var company) ? Str(company, "name") : null).OfType<string>()
            .Distinct().ToList() is { Count: > 0 } names ? string.Join(", ", names) : null;
        int? year = Long(game, "first_release_date") is { } unix ? DateTimeOffset.FromUnixTimeSeconds(unix).Year : null;
        var platforms = Array(game, "platforms").Select(p => p.ValueKind == JsonValueKind.Number ? p.GetInt32() : -1)
            .Select(p => PlatformCodes.GetValueOrDefault(p)).OfType<string>().Distinct().ToList();
        var (modes, minPlayers, maxPlayers) = ReadModes(game);
        var cover = game.TryGetProperty("cover", out var c) ? Str(c, "image_id") : null;
        var rating = Rounded(game, "rating");
        var url = Str(game, "url");
        return new IgdbAnswer(new IgdbFacts(id, url is not null && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url : null,
            rating, rating is null ? null : Int(game, "rating_count"), Rounded(game, "aggregated_rating"), year, Company("developer"),
            Company("publisher"), Array(game, "genres").Select(g => Str(g, "name")).OfType<string>().ToList(), platforms, modes, minPlayers,
            maxPlayers, Str(game, "summary")),
            string.IsNullOrWhiteSpace(cover) ? null : $"https://images.igdb.com/igdb/image/upload/t_cover_big/{Uri.EscapeDataString(cover)}.jpg");
    }

    private static (List<string> Modes, int? Min, int? Max) ReadModes(JsonElement game)
    {
        var slugs = Array(game, "game_modes").Select(m => Str(m, "slug")).OfType<string>().ToHashSet();
        var multi = Array(game, "multiplayer_modes").ToList();
        bool Any(string flag) => multi.Any(m => m.TryGetProperty(flag, out var v) && v.ValueKind == JsonValueKind.True);
        var modes = new List<string>();
        if (slugs.Contains("single-player")) modes.Add("solo");
        if (slugs.Contains("co-operative") || Any("offlinecoop") || Any("onlinecoop"))
        {
            if (Any("offlinecoop")) modes.Add("coop-local");
            if (Any("onlinecoop") || !Any("offlinecoop")) modes.Add("coop-online");
        }
        if (slugs.Contains("split-screen")) modes.Add("versus-local");
        if (slugs.Contains("multiplayer") || slugs.Contains("massively-multiplayer-online-mmo")) modes.Add("versus-online");
        var most = multi.SelectMany(m => new[] { "offlinemax", "onlinemax", "offlinecoopmax", "onlinecoopmax" }.Select(k => Int(m, k) ?? 0)).DefaultIfEmpty(0).Max();
        int? max = most > 0 ? Math.Min(most, VideoGame.MaxPlayerCount) : slugs.Count > 0 && slugs.SetEquals(["single-player"]) ? 1 : null;
        return (modes.Distinct().ToList(), max is null ? null : 1, max);
    }

    private async Task<JsonDocument> PostAsync(string path, string body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(O.IgdbBaseUrl.TrimEnd('/') + "/" + path))
        {
            Content = new StringContent(body, Encoding.UTF8, "text/plain"),
        };
        request.Headers.Add("Client-ID", O.IgdbClientId!.Trim());
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized) _token = null;
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"api.igdb.com answered {(int)response.StatusCode}.", null, response.StatusCode);
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;
        await _tokenLock.WaitAsync(ct);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;
            var url = $"{O.IgdbTokenUrl}?client_id={Uri.EscapeDataString(O.IgdbClientId!.Trim())}" +
                $"&client_secret={Uri.EscapeDataString(O.IgdbClientSecret!.Trim())}&grant_type=client_credentials";
            using var response = await http.PostAsync(url, null, ct);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"id.twitch.tv answered {(int)response.StatusCode}.", null, response.StatusCode);
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var token = Str(document.RootElement, "access_token") ?? throw new HttpRequestException("id.twitch.tv sent no token.");
            var seconds = Long(document.RootElement, "expires_in") ?? 3600;
            _token = token;
            _tokenExpires = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, seconds - 60));
            logger.LogInformation("Jeton IGDB obtenu, valable {Seconds} s.", seconds);
            return token;
        }
        finally { _tokenLock.Release(); }
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");

    private static IEnumerable<JsonElement> Array(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : [];

    private static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()?.Trim() : null;

    private static int? Int(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

    private static long? Long(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var i) ? i : null;

    private static int? Rounded(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetDouble(out var d) && d is >= 0 and <= 100 ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : null;

    /// <summary>Lower case, without accents, punctuation and spaces.</summary>
    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
        }
        return builder.ToString();
    }
}
