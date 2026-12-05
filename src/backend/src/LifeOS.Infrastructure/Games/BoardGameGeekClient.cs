using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using LifeOS.Application.Games;
using LifeOS.Domain.Games;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LifeOS.Infrastructure.Games;

/// <summary>The BoardGameGeek application token (ADR 0029). Without it, nothing is looked up.</summary>
public sealed class BoardGameGeekOptions
{
    public const string Section = "PublicRatings";

    public string? BggApiToken { get; set; }
    public string BggBaseUrl { get; set; } = "https://boardgamegeek.com/xmlapi2/";
}

/// <summary>
/// Asks BoardGameGeek's XML API 2 (ADR 0029): a search by name among base games or expansions, keeping the result whose name
/// (primary or alternate) is exactly the one typed, else the first one; then the game itself with its statistics. Throws when
/// BGG does not answer (down, token refused, request queued with 202, limit reached with 429).
/// </summary>
public sealed class BoardGameGeekClient(HttpClient http, IOptions<BoardGameGeekOptions> options, ILogger<BoardGameGeekClient> logger)
    : IBoardGameGeekSource
{
    private BoardGameGeekOptions O => options.Value;

    public bool Enabled => !string.IsNullOrWhiteSpace(O.BggApiToken);

    public async Task<BggAnswer> LookupAsync(BggQuery query, CancellationToken ct)
    {
        if (!Enabled) throw new InvalidOperationException("BoardGameGeek n'est pas configuré.");
        var id = query.BggId ?? await SearchAsync(query, ct);
        if (id is null) return new BggAnswer(BggFacts.NotFound, null);
        var thing = await GetXmlAsync("thing", [("id", id.Value.ToString(CultureInfo.InvariantCulture)), ("stats", "1")], ct);
        var item = thing.Root?.Elements("item").FirstOrDefault();
        if (item is null)
        {
            logger.LogInformation("BoardGameGeek ne connaît pas le jeu {BggId}.", id);
            return new BggAnswer(BggFacts.NotFound, null);
        }
        return Read(item, id.Value);
    }

    /// <summary>Reads one <c>item</c> of the thing answer.</summary>
    public static BggAnswer Read(XElement item, int id)
    {
        var ratings = item.Element("statistics")?.Element("ratings");
        var votes = Int(ratings?.Element("usersrated"));
        var average = votes > 0 ? Decimal(ratings?.Element("average")) : null;
        var rank = ratings?.Element("ranks")?.Elements("rank")
            .Where(r => (string?)r.Attribute("name") == "boardgame").Select(r => Int(r)).FirstOrDefault();
        string? People(string type)
        {
            var names = item.Elements("link").Where(l => (string?)l.Attribute("type") == type)
                .Select(l => ((string?)l.Attribute("value"))?.Trim()).OfType<string>()
                .Where(n => n.Length > 0 && n != "(Uncredited)" && n != "(Unknown)").Distinct().ToList();
            return names.Count == 0 ? null : string.Join(", ", names);
        }
        var image = item.Element("image")?.Value.Trim();
        var facts = new BggFacts(id, average is >= 0 and <= 10 ? Math.Round(average.Value, 1) : null, votes, rank is >= 1 ? rank : null,
            Positive(item.Element("minplayers")), Positive(item.Element("maxplayers")),
            Positive(item.Element("minplaytime")), Positive(item.Element("maxplaytime")),
            Positive(item.Element("minage")), Positive(item.Element("yearpublished")),
            People("boardgamedesigner"), People("boardgamepublisher"));
        return new BggAnswer(facts, image is { Length: > 0 } && image.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? image : null);
    }

    private async Task<int?> SearchAsync(BggQuery query, CancellationToken ct)
    {
        var type = query.IsExtension ? "boardgameexpansion" : "boardgame";
        var xml = await GetXmlAsync("search", [("query", query.Name), ("type", type)], ct);
        // A search among base games also lists expansions: keep the asked kind when BGG says it.
        var results = (xml.Root?.Elements("item") ?? [])
            .Select(i => (Id: (int?)Int(i.Attribute("id")?.Value), Type: (string?)i.Attribute("type"),
                Name: (string?)i.Element("name")?.Attribute("value")))
            .Where(r => r.Id is > 0 && (r.Type is null || r.Type == type)).ToList();
        if (results.Count == 0) return null;
        var wanted = Normalize(query.Name);
        return (results.FirstOrDefault(r => r.Name is not null && Normalize(r.Name) == wanted) is { Id: not null } exact ? exact : results[0]).Id;
    }

    private async Task<XDocument> GetXmlAsync(string path, (string Name, string Value)[] parameters, CancellationToken ct)
    {
        var query = string.Join('&', parameters.Select(p => $"{Uri.EscapeDataString(p.Name)}={Uri.EscapeDataString(p.Value)}"));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(O.BggBaseUrl.TrimEnd('/') + "/" + path + "?" + query));
        request.Headers.Accept.ParseAdd("application/xml");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", O.BggApiToken!.Trim());
        using var response = await http.SendAsync(request, ct);
        // 202: BGG queued the request and answers later; it is retried at the next refresh like a failure.
        if (response.StatusCode == HttpStatusCode.Accepted || !response.IsSuccessStatusCode)
            throw new HttpRequestException($"boardgamegeek.com answered {(int)response.StatusCode}.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, Async = true });
        return await XDocument.LoadAsync(reader, LoadOptions.None, ct);
    }

    private static int? Int(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : null;

    private static int? Int(XElement? e) => Int((string?)e?.Attribute("value"));

    private static int? Positive(XElement? e) => Int(e) is > 0 and var v ? v : null;

    private static decimal? Decimal(XElement? e) =>
        decimal.TryParse((string?)e?.Attribute("value"), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

    /// <summary>Lower case, without accents, punctuation and spaces: « Les Aventuriers du Rail » = « les aventuriers du rail ».</summary>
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
