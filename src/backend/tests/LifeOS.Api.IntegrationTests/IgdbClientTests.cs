using System.Net;
using System.Text;
using LifeOS.Application.VideoGames;
using LifeOS.Infrastructure.VideoGames;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0042: IGDB is searched by title with a Twitch token kept in memory, or read by id or slug. No network.</summary>
public sealed class IgdbClientTests
{
    private sealed class FakeIgdb(Func<Uri, string, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<(Uri Url, string Body, string? ClientId, string? Authorization)> Asked { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Asked.Add((request.RequestUri!, body, request.Headers.TryGetValues("Client-ID", out var id) ? id.Single() : null,
                request.Headers.Authorization?.ToString()));
            var (status, text) = answer(request.RequestUri!, body);
            return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }

    private static (IgdbClient Client, FakeIgdb Site) Client(Func<Uri, string, (HttpStatusCode, string)> answer, string? secret = "s3cret")
    {
        var site = new FakeIgdb(answer);
        var options = Options.Create(new IgdbOptions { IgdbClientId = "cid", IgdbClientSecret = secret });
        return (new IgdbClient(new HttpClient(site), options, NullLogger<IgdbClient>.Instance), site);
    }

    private const string Token = """{"access_token":"tok","expires_in":3600,"token_type":"bearer"}""";

    private const string Games = """
        [
          {"id":1,"name":"Hades II","slug":"hades-ii","url":"https://www.igdb.com/games/hades-ii","rating":90.2},
          {"id":113112,"name":"Hadès","slug":"hades","url":"https://www.igdb.com/games/hades","rating":88.4,"rating_count":1200,
           "aggregated_rating":93.5,"first_release_date":1600128000,"summary":"Fuis les Enfers.",
           "cover":{"id":5,"image_id":"co2i1c"},
           "genres":[{"id":1,"name":"Roguelike"},{"id":2,"name":"Action"}],
           "platforms":[6,130,9999],
           "game_modes":[{"id":1,"slug":"single-player"},{"id":2,"slug":"co-operative"}],
           "multiplayer_modes":[{"id":3,"offlinecoop":true,"onlinecoop":false,"offlinecoopmax":2}],
           "involved_companies":[{"developer":true,"publisher":false,"company":{"name":"Supergiant Games"}},
                                 {"developer":false,"publisher":true,"company":{"name":"Supergiant Games"}},
                                 {"developer":false,"publisher":true,"company":{"name":"Private Division"}}]}
        ]
        """;

    private static (HttpStatusCode, string) Site(Uri url, string body) =>
        url.Host == "id.twitch.tv" ? (HttpStatusCode.OK, Token) : (HttpStatusCode.OK, Games);

    [Fact]
    public async Task A_title_is_searched_keeping_the_exact_name_and_the_token_is_reused()
    {
        var (client, site) = Client(Site);
        var answer = await client.LookupAsync(new IgdbQuery("hades", null), default);
        var facts = answer.Facts;
        Assert.Equal((113112, 88, 1200, 94), (facts.Id, facts.Rating, facts.Votes, facts.CriticRating));
        Assert.Equal(("https://www.igdb.com/games/hades", 2020, "Supergiant Games", "Supergiant Games, Private Division"),
            (facts.Url, facts.Year, facts.Developer, facts.Publisher));
        Assert.Equal(["Roguelike", "Action"], facts.Genres);
        Assert.Equal(["pc", "switch"], facts.Platforms);
        Assert.Equal(["solo", "coop-local"], facts.Modes);
        Assert.Equal((1, 2, "Fuis les Enfers."), (facts.MinPlayers, facts.MaxPlayers, facts.Description));
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_cover_big/co2i1c.jpg", answer.CoverUrl);

        var games = site.Asked.Single(a => a.Url.Host == "api.igdb.com");
        Assert.Contains("search \"hades\"", games.Body);
        Assert.Equal(("cid", "Bearer tok"), (games.ClientId, games.Authorization));
        await client.LookupAsync(new IgdbQuery("hades", null), default);
        Assert.Single(site.Asked, a => a.Url.Host == "id.twitch.tv");
    }

    [Fact]
    public async Task A_fix_reads_the_game_by_id_or_by_slug_and_nothing_found_is_not_an_error()
    {
        var (client, site) = Client(Site);
        Assert.Equal(1, (await client.LookupAsync(new IgdbQuery("Peu importe", 7), default)).Facts.Id);
        Assert.Contains("where id = 7;", site.Asked.Last().Body);
        await client.LookupAsync(new IgdbQuery("Peu importe", null, "hades"), default);
        Assert.Contains("where slug = \"hades\";", site.Asked.Last().Body);

        var (empty, _) = Client((url, _) => url.Host == "id.twitch.tv" ? (HttpStatusCode.OK, Token) : (HttpStatusCode.OK, "[]"));
        Assert.Null((await empty.LookupAsync(new IgdbQuery("Inconnu", null), default)).Facts.Id);
    }

    [Fact]
    public async Task A_refused_token_or_a_site_down_throws_and_without_a_secret_nothing_is_asked()
    {
        var (denied, _) = Client((_, _) => (HttpStatusCode.Forbidden, "{}"));
        await Assert.ThrowsAsync<HttpRequestException>(() => denied.LookupAsync(new IgdbQuery("Hades", null), default));
        var (down, _) = Client((url, _) => url.Host == "id.twitch.tv" ? (HttpStatusCode.OK, Token) : (HttpStatusCode.ServiceUnavailable, ""));
        await Assert.ThrowsAsync<HttpRequestException>(() => down.LookupAsync(new IgdbQuery("Hades", null), default));
        var (off, site) = Client(Site, secret: null);
        Assert.False(off.Enabled);
        await Assert.ThrowsAsync<InvalidOperationException>(() => off.LookupAsync(new IgdbQuery("Hades", null), default));
        Assert.Empty(site.Asked);
    }
}
