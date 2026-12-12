using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LifeOS.Application.Screen;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Screen;

/// <summary>Keys of the rating sites (ADR 0027). A site without a key is never asked; without any key nothing is looked up.</summary>
public sealed class PublicRatingsOptions
{
    public const string Section = "PublicRatings";

    /// <summary>TMDB API key (v3) or read access token (v4, a JWT, sent as a bearer token).</summary>
    public string? TmdbApiKey { get; set; }
    public string? OmdbApiKey { get; set; }
    public string TmdbBaseUrl { get; set; } = "https://api.themoviedb.org/3/";
    public string TmdbImageBaseUrl { get; set; } = "https://image.tmdb.org/t/p/w500";
    public string OmdbBaseUrl { get; set; } = "https://www.omdbapi.com/";
}

/// <summary>
/// Asks TMDB, then OMDb (ADR 0027). TMDB's details in French also give the synopsis kept as the title's summary. TMDB is searched in French with the title, year and type (or read by its id when known),
/// keeping the result whose title matches exactly, else the first one; OMDb is asked with the IMDb id TMDB gave, else with
/// the original title and year. A site that fails is logged and skipped; the other still answers.
/// </summary>
public sealed class PublicRatingsClient(HttpClient http, IOptions<PublicRatingsOptions> options, ILogger<PublicRatingsClient> logger)
    : IPublicRatingsSource
{
    public const string HttpClientName = "public-ratings";

    private PublicRatingsOptions O => options.Value;
    private bool HasTmdb => !string.IsNullOrWhiteSpace(O.TmdbApiKey);
    private bool HasOmdb => !string.IsNullOrWhiteSpace(O.OmdbApiKey);

    public bool Enabled => HasTmdb || HasOmdb;

    public async Task<PublicRatingsResult> LookupAsync(PublicRatingsQuery query, CancellationToken ct)
    {
        TmdbAnswer? tmdb = null;
        string? originalTitle = null;
        var complete = true;
        if (HasTmdb)
        {
            try { (tmdb, originalTitle) = await TmdbAsync(query, ct); }
            catch (Exception e) when (IsSiteFailure(e, ct))
            {
                logger.LogWarning(e, "TMDB n'a pas répondu pour « {Title} ».", query.Title);
                complete = false;
            }
        }
        OmdbAnswer? omdb = null;
        if (HasOmdb)
        {
            try { omdb = await OmdbAsync(query, tmdb?.ImdbId ?? query.ImdbId, originalTitle, ct); }
            catch (Exception e) when (IsSiteFailure(e, ct))
            {
                logger.LogWarning(e, "OMDb n'a pas répondu pour « {Title} ».", query.Title);
                complete = false;
            }
        }
        return new PublicRatingsResult(tmdb, omdb, complete);
    }

    private static bool IsSiteFailure(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException
        || (e is TaskCanceledException && !ct.IsCancellationRequested);

    // TMDB

    private async Task<(TmdbAnswer Answer, string? OriginalTitle)> TmdbAsync(PublicRatingsQuery query, CancellationToken ct)
    {
        var type = query.Kind == "series" ? "tv" : "movie";
        var id = query.TmdbId ?? await TmdbSearchAsync(type, query, ct);
        if (id is null) return (new TmdbAnswer(null, null, null, null, null), null);
        using var details = await GetJsonAsync(TmdbUrl($"{type}/{id}", ("language", "fr-FR"), ("append_to_response", "external_ids")), ct);
        if (details is null) return (new TmdbAnswer(null, null, null, null, null), null); // id unknown to TMDB
        var root = details.RootElement;
        var imdb = String(root, "imdb_id") ?? (root.TryGetProperty("external_ids", out var ext) ? String(ext, "imdb_id") : null);
        var votes = Int(root, "vote_count");
        var rating = votes > 0 ? Decimal(root, "vote_average") : null;
        var poster = String(root, "poster_path") is { } path ? O.TmdbImageBaseUrl.TrimEnd('/') + path : null;
        var original = String(root, type == "tv" ? "original_name" : "original_title");
        return (new TmdbAnswer(id, imdb is { } i && IsImdb(i) ? i : null, rating, votes, poster, String(root, "overview")), original);
    }

    /// <summary>The best result of a search: an exact title (or original title) of the year given, else the first one.</summary>
    private async Task<int?> TmdbSearchAsync(string type, PublicRatingsQuery query, CancellationToken ct)
    {
        var yearParameter = type == "tv" ? "first_air_date_year" : "year";
        var parameters = new List<(string, string)> { ("query", query.Title), ("language", "fr-FR"), ("include_adult", "false") };
        if (query.Year is { } year) parameters.Add((yearParameter, year.ToString(CultureInfo.InvariantCulture)));
        var results = await TmdbResultsAsync(TmdbUrl($"search/{type}", [.. parameters]), ct);
        if (results.Count == 0 && query.Year is { } y)
        {
            // The year typed may be the French release: accept a result one year apart.
            results = (await TmdbResultsAsync(TmdbUrl($"search/{type}", ("query", query.Title), ("language", "fr-FR"), ("include_adult", "false")), ct))
                .Where(r => r.Year is { } ry && Math.Abs(ry - y) <= 1).ToList();
        }
        if (results.Count == 0) return null;
        var wanted = Normalize(query.Title);
        return (results.FirstOrDefault(r => r.Titles.Any(t => Normalize(t) == wanted)) ?? results[0]).Id;
    }

    private sealed record TmdbResult(int Id, string[] Titles, int? Year);

    private async Task<List<TmdbResult>> TmdbResultsAsync(Uri url, CancellationToken ct)
    {
        using var json = await GetJsonAsync(url, ct) ?? throw new InvalidOperationException("TMDB search answered 404.");
        if (!json.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return [];
        return results.EnumerateArray().Take(10).Select(r =>
        {
            var titles = new[] { "title", "original_title", "name", "original_name" }.Select(p => String(r, p)).OfType<string>().ToArray();
            var date = String(r, "release_date") ?? String(r, "first_air_date");
            int? year = date is { Length: >= 4 } && int.TryParse(date[..4], CultureInfo.InvariantCulture, out var v) ? v : null;
            return new TmdbResult(Int(r, "id") ?? 0, titles, year);
        }).Where(r => r.Id > 0).ToList();
    }

    private Uri TmdbUrl(string path, params (string Name, string Value)[] parameters)
    {
        var key = O.TmdbApiKey!.Trim();
        var all = IsBearer(key) ? parameters : [.. parameters, ("api_key", key)];
        return Url(O.TmdbBaseUrl, path, all);
    }

    // A v4 read access token is a JWT; a v3 key is 32 hexadecimal characters.
    private static bool IsBearer(string key) => key.Count(c => c == '.') == 2;

    // OMDb

    private async Task<OmdbAnswer> OmdbAsync(PublicRatingsQuery query, string? imdbId, string? originalTitle, CancellationToken ct)
    {
        var parameters = new List<(string, string)> { ("apikey", O.OmdbApiKey!.Trim()) };
        if (imdbId is not null) parameters.Add(("i", imdbId));
        else
        {
            parameters.Add(("t", originalTitle ?? query.Title));
            parameters.Add(("type", query.Kind == "series" ? "series" : "movie"));
            if (query.Year is { } year) parameters.Add(("y", year.ToString(CultureInfo.InvariantCulture)));
        }
        using var json = await GetJsonAsync(Url(O.OmdbBaseUrl, "", [.. parameters]), ct)
            ?? throw new InvalidOperationException("OMDb answered 404.");
        var root = json.RootElement;
        if (String(root, "Response") != "True")
        {
            var error = String(root, "Error") ?? "";
            // « Movie not found! » / « Series not found! » / « Incorrect IMDb ID. » is an answer; a refused key or a limit is not.
            if (error.Contains("not found", StringComparison.OrdinalIgnoreCase) || error.Contains("Incorrect IMDb", StringComparison.OrdinalIgnoreCase))
                return new OmdbAnswer(null, null, null, null, null);
            throw new InvalidOperationException($"OMDb: {error}");
        }
        int? rotten = null;
        if (root.TryGetProperty("Ratings", out var ratings) && ratings.ValueKind == JsonValueKind.Array)
        {
            var value = ratings.EnumerateArray().Where(r => String(r, "Source") == "Rotten Tomatoes").Select(r => String(r, "Value")).FirstOrDefault();
            if (value is not null && int.TryParse(value.TrimEnd('%'), CultureInfo.InvariantCulture, out var percent) && percent is >= 0 and <= 100)
                rotten = percent;
        }
        var id = String(root, "imdbID");
        return new OmdbAnswer(id is not null && IsImdb(id) ? id : null,
            ParseDecimal(String(root, "imdbRating")) is { } imdb and >= 0 and <= 10 ? imdb : null,
            ParseInt(String(root, "imdbVotes")?.Replace(",", "")),
            rotten,
            ParseInt(String(root, "Metascore")) is { } meta and >= 0 and <= 100 ? meta : null);
    }

    // HTTP and JSON helpers

    /// <returns>Null on 404; throws on any other failure.</returns>
    private async Task<JsonDocument?> GetJsonAsync(Uri url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/json");
        if (url.AbsoluteUri.StartsWith(O.TmdbBaseUrl, StringComparison.OrdinalIgnoreCase) && IsBearer(O.TmdbApiKey!.Trim()))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", O.TmdbApiKey.Trim());
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"{url.Host} answered {(int)response.StatusCode}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }

    private static Uri Url(string baseUrl, string path, (string Name, string Value)[] parameters)
    {
        var query = string.Join('&', parameters.Select(p => $"{Uri.EscapeDataString(p.Name)}={Uri.EscapeDataString(p.Value)}"));
        return new Uri(baseUrl.TrimEnd('/') + "/" + path + "?" + query);
    }

    private static string? String(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(v.GetString()) && v.GetString() != "N/A" ? v.GetString()!.Trim() : null;

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;

    private static decimal? Decimal(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) && d is >= 0 and <= 10
            ? Math.Round(d, 1) : null;

    private static decimal? ParseDecimal(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    private static int? ParseInt(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) && i >= 0 ? i : null;

    private static bool IsImdb(string id) => LifeOS.Domain.Screen.ScreenTitle.IsImdbId(id);

    /// <summary>Lower case, without accents, punctuation and spaces: « L'Été dernier » = « l ete dernier ».</summary>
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
