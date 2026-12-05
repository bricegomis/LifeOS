using System.Net;
using System.Text;
using LifeOS.Application.Games;
using LifeOS.Infrastructure.Games;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0029: BoardGameGeek's XML API is searched by name, then read with its statistics, with the token. No network.</summary>
public sealed class BoardGameGeekClientTests
{
    private sealed class FakeBgg(Func<Uri, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];
        public List<string?> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!);
            Authorizations.Add(request.Headers.Authorization?.ToString());
            var (status, body) = answer(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "text/xml") });
        }
    }

    private static (BoardGameGeekClient Client, FakeBgg Site) Client(Func<Uri, (HttpStatusCode, string)> answer, string? token = "t0ken")
    {
        var site = new FakeBgg(answer);
        var options = Options.Create(new BoardGameGeekOptions { BggApiToken = token });
        return (new BoardGameGeekClient(new HttpClient(site), options, NullLogger<BoardGameGeekClient>.Instance), site);
    }

    private const string Search = """
        <?xml version="1.0" encoding="utf-8"?>
        <items total="3" termsofuse="https://boardgamegeek.com/xmlapi/termsofuse">
          <item type="boardgame" id="9209"><name type="primary" value="Ticket to Ride"/><yearpublished value="2004"/></item>
          <item type="boardgameexpansion" id="31627"><name type="alternate" value="Les Aventuriers du Rail : Europa 1912"/></item>
          <item type="boardgame" id="14996"><name type="alternate" value="Les Aventuriers du Rail : Europe"/><yearpublished value="2005"/></item>
        </items>
        """;
    private const string Thing = """
        <?xml version="1.0" encoding="utf-8"?>
        <items termsofuse="https://boardgamegeek.com/xmlapi/termsofuse">
          <item type="boardgame" id="14996">
            <thumbnail>https://cf.geekdo-images.com/t.jpg</thumbnail>
            <image>https://cf.geekdo-images.com/box.jpg</image>
            <name type="primary" sortindex="1" value="Ticket to Ride: Europe"/>
            <name type="alternate" sortindex="1" value="Les Aventuriers du Rail : Europe"/>
            <yearpublished value="2005"/><minplayers value="2"/><maxplayers value="5"/>
            <playingtime value="60"/><minplaytime value="30"/><maxplaytime value="60"/><minage value="8"/>
            <link type="boardgamecategory" id="1" value="Trains"/>
            <link type="boardgamedesigner" id="9" value="Alan R. Moon"/>
            <link type="boardgamepublisher" id="4" value="Days of Wonder"/>
            <link type="boardgamepublisher" id="5" value="(Unknown)"/>
            <statistics page="1"><ratings>
              <usersrated value="31234"/><average value="7.5412"/><bayesaverage value="7.4"/>
              <ranks><rank type="subtype" id="1" name="boardgame" friendlyname="Board Game Rank" value="134" bayesaverage="7.4"/>
                <rank type="family" id="5499" name="familygames" friendlyname="Family Game Rank" value="20" bayesaverage="7.4"/></ranks>
            </ratings></statistics>
          </item>
        </items>
        """;

    [Fact]
    public async Task The_exact_name_among_base_games_is_read_with_its_statistics()
    {
        var (client, site) = Client(uri => uri.AbsolutePath switch
        {
            "/xmlapi2/search" => (HttpStatusCode.OK, Search),
            _ => (HttpStatusCode.OK, Thing),
        });

        var answer = await client.LookupAsync(new BggQuery("les aventuriers du rail : EUROPE", false, null), default);

        Assert.Equal(14996, answer.Facts.Id);
        Assert.Equal((7.5m, 31234, 134), (answer.Facts.Rating, answer.Facts.Votes, answer.Facts.Rank));
        Assert.Equal((2, 5, 30, 60, 8, 2005), (answer.Facts.MinPlayers!.Value, answer.Facts.MaxPlayers!.Value, answer.Facts.MinMinutes!.Value,
            answer.Facts.MaxMinutes!.Value, answer.Facts.MinAge!.Value, answer.Facts.Year!.Value));
        Assert.Equal(("Alan R. Moon", "Days of Wonder"), (answer.Facts.Authors, answer.Facts.Publisher));
        Assert.Equal("https://cf.geekdo-images.com/box.jpg", answer.ImageUrl);
        Assert.Contains("type=boardgame", site.Asked[0].Query);
        Assert.Contains("id=14996", site.Asked[1].Query);
        Assert.Contains("stats=1", site.Asked[1].Query);
        Assert.All(site.Authorizations, a => Assert.Equal("Bearer t0ken", a));
    }

    [Fact]
    public async Task An_extension_is_searched_among_expansions_and_a_known_id_is_read_directly()
    {
        var (client, site) = Client(uri => uri.AbsolutePath switch
        {
            "/xmlapi2/search" => (HttpStatusCode.OK, """<items total="0"></items>"""),
            _ => (HttpStatusCode.OK, Thing),
        });

        var none = await client.LookupAsync(new BggQuery("Europa 1912", true, null), default);
        Assert.Null(none.Facts.Id);
        Assert.Contains("type=boardgameexpansion", site.Asked[0].Query);
        Assert.Single(site.Asked);

        var known = await client.LookupAsync(new BggQuery("Peu importe", false, 14996), default);
        Assert.Equal(14996, known.Facts.Id);
        Assert.Equal("/xmlapi2/thing", site.Asked[^1].AbsolutePath);
    }

    [Theory]
    [InlineData(HttpStatusCode.Accepted)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task A_queued_refused_or_limited_request_is_a_failure(HttpStatusCode status)
    {
        var (client, _) = Client(_ => (status, ""));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.LookupAsync(new BggQuery("Azul", false, null), default));
    }

    [Fact]
    public async Task Without_a_token_nothing_is_asked()
    {
        var (client, site) = Client(_ => (HttpStatusCode.OK, Search), token: " ");
        Assert.False(client.Enabled);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.LookupAsync(new BggQuery("Azul", false, null), default));
        Assert.Empty(site.Asked);
    }
}
