using System.Net;
using System.Text;
using LifeOS.Application.Screen;
using LifeOS.Infrastructure.Screen;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0027: TMDB first, OMDb next with the IMDb id TMDB gave; a site that fails never stops the other one. No network.</summary>
public sealed class PublicRatingsClientTests
{
    private sealed class FakeSites(Func<Uri, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<Uri> Asked { get; } = [];
        public List<string?> Authorizations { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!);
            Authorizations.Add(request.Headers.Authorization?.ToString());
            var (status, body) = answer(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static (PublicRatingsClient Client, FakeSites Sites) Client(Func<Uri, (HttpStatusCode, string)> answer, string? tmdb = "k3y",
        string? omdb = "0mdb")
    {
        var sites = new FakeSites(answer);
        var options = Options.Create(new PublicRatingsOptions { TmdbApiKey = tmdb, OmdbApiKey = omdb });
        return (new PublicRatingsClient(new HttpClient(sites), options, NullLogger<PublicRatingsClient>.Instance), sites);
    }

    private const string Search = """
        {"results":[
          {"id":11,"title":"Les Autres","original_title":"The Others 2","release_date":"2023-05-01"},
          {"id":976893,"title":"Perfect Days","original_title":"Perfect Days","release_date":"2023-11-29"}]}
        """;
    private const string Details = """
        {"id":976893,"title":"Perfect Days","original_title":"Perfect Days","vote_average":7.846,"vote_count":812,
         "overview":"Hirayama nettoie les toilettes publiques de Tokyo.","poster_path":"/abc.jpg","imdb_id":"tt27503384","external_ids":{"imdb_id":"tt27503384"}}
        """;
    private const string Omdb = """
        {"Response":"True","imdbID":"tt27503384","imdbRating":"7.9","imdbVotes":"45,210","Metascore":"80",
         "Ratings":[{"Source":"Internet Movie Database","Value":"7.9/10"},{"Source":"Rotten Tomatoes","Value":"96%"}]}
        """;

    [Fact]
    public async Task Tmdb_finds_the_exact_title_and_omdb_is_asked_with_its_imdb_id()
    {
        var (client, sites) = Client(uri => uri.AbsolutePath switch
        {
            "/3/search/movie" => (HttpStatusCode.OK, Search),
            "/3/movie/976893" => (HttpStatusCode.OK, Details),
            _ => (HttpStatusCode.OK, Omdb),
        });

        var result = await client.LookupAsync(new PublicRatingsQuery("film", "Perfect days", 2023, null, null), default);

        Assert.True(result.Complete);
        Assert.Equal(new TmdbAnswer(976893, "tt27503384", 7.8m, 812, "https://image.tmdb.org/t/p/w500/abc.jpg",
            "Hirayama nettoie les toilettes publiques de Tokyo."), result.Tmdb);
        Assert.Equal(new OmdbAnswer("tt27503384", 7.9m, 45210, 96, 80), result.Omdb);
        Assert.Contains("language=fr-FR", sites.Asked[0].Query);
        Assert.Contains("year=2023", sites.Asked[0].Query);
        Assert.Contains("api_key=k3y", sites.Asked[0].Query);
        Assert.Contains("i=tt27503384", sites.Asked[2].Query);
    }

    [Fact]
    public async Task When_tmdb_is_down_omdb_still_answers_with_the_title()
    {
        var (client, sites) = Client(uri => uri.Host == "api.themoviedb.org"
            ? (HttpStatusCode.ServiceUnavailable, "{}")
            : (HttpStatusCode.OK, Omdb));

        var result = await client.LookupAsync(new PublicRatingsQuery("series", "Severance", 2022, null, null), default);

        Assert.False(result.Complete);
        Assert.Null(result.Tmdb);
        Assert.Equal(7.9m, result.Omdb!.Imdb);
        var omdb = sites.Asked.Single(u => u.Host == "www.omdbapi.com").Query;
        Assert.Contains("t=Severance", omdb);
        Assert.Contains("type=series", omdb);
    }

    [Fact]
    public async Task Nothing_found_is_an_answer_and_a_refused_key_is_not()
    {
        var (client, _) = Client(uri => uri.Host == "api.themoviedb.org"
            ? (HttpStatusCode.OK, """{"results":[]}""")
            : (HttpStatusCode.OK, """{"Response":"False","Error":"Movie not found!"}"""));
        var none = await client.LookupAsync(new PublicRatingsQuery("film", "Introuvable", null, null, null), default);
        Assert.True(none.Complete);
        Assert.Equal(new TmdbAnswer(null, null, null, null, null), none.Tmdb);
        Assert.Equal(new OmdbAnswer(null, null, null, null, null), none.Omdb);

        var (limited, _) = Client(_ => (HttpStatusCode.OK, """{"Response":"False","Error":"Request limit reached!"}"""), tmdb: null);
        var refused = await limited.LookupAsync(new PublicRatingsQuery("film", "Perfect Days", 2023, null, null), default);
        Assert.False(refused.Complete);
        Assert.Null(refused.Omdb);
    }

    [Fact]
    public async Task A_known_tmdb_id_is_read_directly_and_a_read_token_is_sent_as_bearer()
    {
        var (client, sites) = Client(uri => (HttpStatusCode.OK, Details), tmdb: "a.b.c", omdb: null);
        Assert.True(client.Enabled);

        var result = await client.LookupAsync(new PublicRatingsQuery("film", "Peu importe", null, 976893, null), default);

        Assert.Equal(976893, result.Tmdb!.TmdbId);
        Assert.Equal("/3/movie/976893", Assert.Single(sites.Asked).AbsolutePath);
        Assert.DoesNotContain("api_key", sites.Asked[0].Query);
        Assert.Equal("Bearer a.b.c", sites.Authorizations[0]);
        Assert.False(Client(_ => (HttpStatusCode.OK, "{}"), tmdb: null, omdb: " ").Client.Enabled);
    }
}
