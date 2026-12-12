using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Screen;
using LifeOS.Application.Screen;
using LifeOS.Application.Screen.Contracts;
using LifeOS.Infrastructure.Files;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0025: the films and series library per household, followed episode by episode, its tools and its read contract.</summary>
[Collection(PostgresCollection.Name)]
public sealed class ScreenTests(PostgresContainerFixture postgres)
{
    private const string Titles = "/api/screen/titles";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static Task<HttpResponseMessage> Create(HttpClient client, string kind, string title, string? state = null,
        string? production = null, List<string>? genres = null, int? duration = null) =>
        client.PostAsJsonAsync(Titles, new ScreenTitleCreateRequest(kind, title, 2022, duration, production, genres, null, state));

    private sealed class FakeRatings : IPublicRatingsSource
    {
        public List<PublicRatingsQuery> Asked { get; } = [];
        public bool Enabled => true;

        public Task<PublicRatingsResult> LookupAsync(PublicRatingsQuery query, CancellationToken ct)
        {
            Asked.Add(query);
            var id = query.TmdbId ?? 976893;
            return Task.FromResult(new PublicRatingsResult(
                new TmdbAnswer(id, id == 976893 ? "tt27503384" : "tt0000042", id == 976893 ? 7.8m : 6.1m, 812, "https://image.tmdb.org/t/p/w500/a.jpg",
                    $"Synopsis {id}."),
                new OmdbAnswer(null, 7.9m, 45210, 96, null), true));
        }
    }

    private sealed class FakePosters : IRemoteImageSource
    {
        public Task<DownloadedImage> DownloadAsync(string url, CancellationToken ct) =>
            Task.FromResult(new DownloadedImage([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 1], "image/png"));
    }

    [Fact]
    public async Task Public_ratings_and_a_missing_poster_come_from_the_rating_sites_at_creation_and_on_request()
    {
        var ratings = new FakeRatings();
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPublicRatingsSource>(ratings).AddSingleton<IRemoteImageSource, FakePosters>();
            // The hourly refresh would also look up the titles of the other tests.
            services.Remove(services.Single(d => d.ImplementationType == typeof(PublicRatingsRefresher)));
        }));
        using var client = app.CreateClient().AsUser(Guid.NewGuid());

        var film = await Read<ScreenTitleDto>(await Create(client, "film", "Perfect Days", duration: 124));
        Assert.Equal(new PublicRatingsQuery("film", "Perfect Days", 2022, null, null), Assert.Single(ratings.Asked));
        Assert.Equal((976893, "tt27503384", 7.8m, 7.9m, 96, (int?)null),
            (film.PublicRatings.TmdbId, film.PublicRatings.ImdbId, film.PublicRatings.Tmdb, film.PublicRatings.Imdb,
                film.PublicRatings.RottenTomatoes, film.PublicRatings.Metacritic));
        Assert.NotNull(film.PublicRatings.CheckedAt);
        Assert.True(film.HasImage);
        Assert.Equal(("Synopsis 976893.", true), (film.Summary, film.SummaryFromTmdb));

        // A wrong match is fixed with the right TMDB id; the poster already there is kept.
        film = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{film.Id}/ratings", new ScreenRatingsRefreshRequest(42)));
        Assert.Equal((42, "tt0000042", 6.1m), (film.PublicRatings.TmdbId, film.PublicRatings.ImdbId, film.PublicRatings.Tmdb));
        Assert.Equal(42, ratings.Asked[^1].TmdbId);

        // Notes or duration edited: no new lookup; a new year: matched again.
        await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{film.Id}",
            new ScreenTitleRequest("Perfect Days", 2022, 125, null, null, "En VO")));
        Assert.Equal(2, ratings.Asked.Count);
        film = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{film.Id}",
            new ScreenTitleRequest("Perfect Days", 2023, 125, null, null, "En VO")));
        Assert.Equal(new PublicRatingsQuery("film", "Perfect Days", 2023, null, null), ratings.Asked[^1]);
        Assert.Equal(976893, film.PublicRatings.TmdbId);
        Assert.Equal("Synopsis 976893.", film.Summary);

        // A summary written by hand stays, whatever TMDB answers; a request without summary keeps it.
        film = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{film.Id}",
            new ScreenTitleRequest("Perfect Days", 2023, 125, null, null, "En VO", "Mon résumé.")));
        film = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{film.Id}/ratings", new ScreenRatingsRefreshRequest(42)));
        film = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{film.Id}",
            new ScreenTitleRequest("Perfect Days", 2023, 125, null, null, "En VO")));
        Assert.Equal(("Mon résumé.", false), (film.Summary, film.SummaryFromTmdb));

        using var other = app.CreateClient().AsUser(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"{Titles}/{film.Id}/ratings", new ScreenRatingsRefreshRequest())).StatusCode);
    }

    [Fact]
    public async Task Without_a_rating_site_key_nothing_is_looked_up()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var film = await Read<ScreenTitleDto>(await Create(client, "film", "Perfect Days"));
        Assert.Equal((null, null, null), (film.PublicRatings.TmdbId, film.PublicRatings.Tmdb, film.PublicRatings.CheckedAt));
        Assert.False(film.HasImage);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync($"{Titles}/{film.Id}/ratings", new ScreenRatingsRefreshRequest())).StatusCode);
    }

    private static Guid Episode(ScreenTitleDto title, int season, int number) =>
        title.Seasons!.Single(s => s.Number == season).Episodes!.Single(e => e.Number == number).Id;

    [Fact]
    public async Task A_series_is_followed_episode_by_episode_rated_per_season_and_watched_again_from_zero()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var created = await Create(client, "series", "Severance", genres: ["SF"]);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var show = await Read<ScreenTitleDto>(created);
        Assert.Equal(("towatch", "running"), (show.State, show.Production));

        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/seasons", new ScreenSeasonCreateRequest(3)));
        show = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{show.Id}/seasons/2/episodes",
            new ScreenEpisodesRequest([new(1, "Hello, Ms. Cobel", new DateOnly(2025, 1, 17)), new(2, null, null)])));
        Assert.Equal([(1, 3), (2, 2)], show.Seasons!.Select(s => (s.Number, s.EpisodeCount)));
        Assert.Equal((1, 1), (show.NextEpisode!.Season, show.NextEpisode.Number));

        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 1, 3)}/tick",
            new ScreenTickRequest(null, UpTo: true)));
        Assert.Equal(("watching", 3, 2, 1), (show.State, show.EpisodesSeen, show.NextEpisode!.Season, show.NextEpisode.Number));
        Assert.Equal("Hello, Ms. Cobel", show.NextEpisode.Title);
        show = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{show.Id}/seasons/1/rating", new ScreenSeasonRatingRequest(9)));
        Assert.Equal(9, show.Seasons![0].Rating);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Titles}/{show.Id}/seasons/1/rating",
            new ScreenSeasonRatingRequest(11))).StatusCode);

        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 2, 2)}/tick",
            new ScreenTickRequest(null, UpTo: true)));
        Assert.Equal(("uptodate", 5), (show.State, show.EpisodesSeen));
        show = await Read<ScreenTitleDto>(await client.DeleteAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 2, 2)}/tick"));
        Assert.Equal("watching", show.State);

        show = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{show.Id}",
            new ScreenTitleRequest("Severance", 2022, null, "cancelled", ["SF", "Thriller"], null)));
        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 2, 2)}/tick",
            new ScreenTickRequest(null)));
        Assert.Equal(("watching", (ScreenEpisodeDto?)null), (show.State, show.NextEpisode));
        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/finish", new ScreenFinishRequest(null, 8, "Frustrant")));
        Assert.Equal(("watched", 8, 1), (show.State, show.LastRating!.Value, show.WatchCount));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 1, 1)}/tick",
            new ScreenTickRequest(null))).StatusCode);

        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/rewatch", new ScreenDayRequest(null)));
        Assert.Equal(("watching", 0, 2), (show.State, show.EpisodesSeen, show.Viewings.Count));
        Assert.Equal((5, 9), (show.Viewings[0].EpisodesSeen, show.Viewings[0].SeasonRatings.Single().Rating));
        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 1, 1)}/tick",
            new ScreenTickRequest(null)));
        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/abandon", new ScreenAbandonRequest(null, "Pas le moment")));
        Assert.Equal(("abandoned", "Pas le moment"), (show.State, show.Viewings[^1].AbandonReason));
        show = await Read<ScreenTitleDto>(await client.PostAsync($"{Titles}/{show.Id}/resume", null));
        Assert.Equal(("watching", 1), (show.State, show.EpisodesSeen));

        show = await Read<ScreenTitleDto>(await client.DeleteAsync($"{Titles}/{show.Id}/seasons/2"));
        Assert.Single(show.Seasons!);
        show = await Read<ScreenTitleDto>(await client.DeleteAsync($"{Titles}/{show.Id}/viewings/{show.Viewings[^1].Id}"));
        Assert.Equal("watched", show.State);
    }

    [Fact]
    public async Task Films_suggestions_and_the_library_filters_by_state_kind_genre_production_and_text()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var dune = await Read<ScreenTitleDto>(await Create(client, "film", "Dune : deuxième partie", genres: ["SF"], duration: 166));
        dune = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{dune.Id}/finish", new ScreenFinishRequest(null, 9, null)));
        dune = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{dune.Id}/finish", new ScreenFinishRequest(null, 0, null)));
        Assert.Equal(("watched", 2, 0), (dune.State, dune.WatchCount, dune.LastRating!.Value));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Titles}/{dune.Id}/resume", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Titles}/{dune.Id}/seasons", new ScreenSeasonCreateRequest(3))).StatusCode);

        var past = await Read<ScreenTitleDto>(await client.PostAsJsonAsync(Titles,
            new ScreenTitleCreateRequest("film", "Anatomie d'une chute", 2023, 151, null, ["Drame"], null, "suggested", "Palme d'or 2023.")));
        Assert.Equal(("suggested", "Palme d'or 2023."), (past.State, past.SuggestionReason));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Titles,
            new ScreenTitleCreateRequest("film", "Sans raison", State: "suggested"))).StatusCode);
        var lives = await Read<ScreenTitleDto>(await client.PostAsJsonAsync(Titles,
            new ScreenTitleCreateRequest("film", "Past Lives", 2023, 106, null, ["Drame"], null, "suggested", "Court.")));
        past = await Read<ScreenTitleDto>(await client.PostAsync($"{Titles}/{past.Id}/accept", null));
        Assert.Equal(("towatch", "Palme d'or 2023."), (past.State, past.SuggestionReason));
        lives = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{lives.Id}/not-wanted", new ScreenReasonRequest("Pas envie")));
        Assert.Equal(("notwanted", (DateOnly?)null), (lives.State, lives.SuggestedOn));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Titles}/{lives.Id}/suggestion",
            new ScreenSuggestionRequest("Encore"))).StatusCode);

        var lost = await Read<ScreenTitleDto>(await Create(client, "series", "Lost", production: "ended", genres: ["Aventure"]));
        var cancelled = await Read<ScreenTitleDto>(await Create(client, "series", "1899", "watched", "cancelled", ["SF"]));
        Assert.Equal(("watched", "cancelled"), (cancelled.State, cancelled.Production));
        var babylon = await Read<ScreenTitleDto>(await Create(client, "film", "Babylon"));
        babylon = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{babylon.Id}/abandon", new ScreenAbandonRequest(null, "Trop bruyant")));
        Assert.Equal("abandoned", babylon.State);

        async Task<List<string>> Names(string query) =>
            (await client.GetFromJsonAsync<List<ScreenTitleDto>>($"{Titles}{query}"))!.Select(t => t.Title).ToList();
        Assert.Equal(["Anatomie d'une chute", "Lost", "1899", "Dune : deuxième partie", "Babylon"], await Names(""));
        Assert.Equal(["Past Lives"], await Names("?state=notwanted"));
        Assert.Equal(["Lost", "1899"], await Names("?kind=series"));
        Assert.Equal(["1899"], await Names("?production=cancelled"));
        Assert.Equal(["Dune : deuxième partie"], await Names("?q=DEUXIEME"));
        Assert.Equal(["1899", "Dune : deuxième partie"], await Names("?genre=sf"));
        Assert.Equal(6, (await Names("?state=any")).Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Titles}?state=stopped")).StatusCode);
        Assert.Equal(["Aventure", "Drame", "SF"], (await client.GetFromJsonAsync<List<string>>($"{Titles}/genres"))!);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Titles}/{lost.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Titles}/{lost.Id}")).StatusCode);
    }

    [Fact]
    public async Task Titles_and_posters_stay_in_their_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var show = await Read<ScreenTitleDto>(await Create(client, "series", "Dark", production: "ended"));
        show = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{show.Id}/seasons", new ScreenSeasonCreateRequest(2)));
        var episode = Episode(show, 1, 1);

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(png);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "affiche.png");
        Assert.True((await Read<ScreenTitleDto>(await client.PutAsync($"{Titles}/{show.Id}/image", form))).HasImage);
        using (var read = await client.GetAsync($"{Titles}/{show.Id}/image"))
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Titles}/{show.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Titles}/{show.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{episode}/tick",
            new ScreenTickRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Titles}/{show.Id}/seasons", new ScreenSeasonCreateRequest(2))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Titles}/{show.Id}",
            new ScreenTitleRequest("Piratage", null, null, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Titles}/{show.Id}/finish", new ScreenFinishRequest(null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Titles}/{show.Id}")).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<ScreenTitleDto>>($"{Titles}?state=any"))!);
        Assert.Empty((await other.GetFromJsonAsync<List<string>>($"{Titles}/genres"))!);

        // A profile of another household is rejected.
        var mine = show.Profiles[0].MemberProfileId;
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(Titles,
            new ScreenTitleCreateRequest("film", "Ailleurs", State: "watched", ProfileIds: [mine]))).StatusCode);
        var theirs = await Read<ScreenTitleDto>(await Create(other, "film", "Chez eux"));
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync($"{Titles}/{theirs.Id}/finish",
            new ScreenFinishRequest(null, Viewers: [new ScreenViewerRequest(mine, 5)]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync($"{Titles}/{theirs.Id}/seen",
            new ScreenProfilesRequest([mine]))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Titles}/{show.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Titles}/{show.Id}/image")).StatusCode);
    }

    [Fact]
    public async Task The_assistant_fills_episodes_ticks_and_suggests_in_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();

        var tools = (await mcp.ListToolsAsync()).Select(tool => tool.Name).ToList();
        Assert.Contains("suggest_screen_title", tools);
        Assert.Contains("set_screen_episodes", tools);

        var bear = await Call(mcp, "create_screen_title", new() { ["kind"] = "series", ["title"] = "The Bear", ["genres"] = new[] { "Comédie" } });
        var bearId = bear.GetProperty("id").GetString();
        await Call(mcp, "set_screen_episodes", new()
        {
            ["titleId"] = bearId, ["season"] = 1,
            ["episodes"] = Enumerable.Range(1, 8).Select(n => new { number = n, title = n == 1 ? "System" : null }).ToArray(),
        });
        var ticked = await Call(mcp, "tick_screen_episode", new() { ["titleId"] = bearId, ["season"] = 1, ["episode"] = 5, ["upTo"] = true });
        Assert.Equal(("watching", 5), (ticked.GetProperty("state").GetString(), ticked.GetProperty("episodesSeen").GetInt32()));
        Assert.Contains("S1E9", await Error(mcp, "tick_screen_episode", new() { ["titleId"] = bearId, ["season"] = 1, ["episode"] = 9 }));
        var rated = await Call(mcp, "rate_screen_season", new() { ["titleId"] = bearId, ["season"] = 1, ["rating"] = 9, ["detail"] = "full" });
        Assert.Equal(9, rated.GetProperty("seasons")[0].GetProperty("rating").GetInt32());

        var dark = await Call(mcp, "create_screen_title", new()
        {
            ["kind"] = "film", ["title"] = "Oppenheimer", ["durationMinutes"] = 180, ["state"] = "watched",
            ["finishedOn"] = "2023-07-22", ["rating"] = 8, ["review"] = "Dense", ["detail"] = "full",
        });
        Assert.Equal(("watched", 8), (dark.GetProperty("state").GetString(), dark.GetProperty("lastRating").GetInt32()));

        var suggested = await Call(mcp, "suggest_screen_title", new()
        {
            ["kind"] = "film", ["title"] = "Anatomie d'une chute", ["reason"] = "Tu aimes les drames denses.", ["durationMinutes"] = 151,
        });
        var suggestedId = suggested.GetProperty("id").GetString();
        Assert.Equal("suggested", suggested.GetProperty("state").GetString());
        Assert.Contains("titleId", await Error(mcp, "suggest_screen_title", new() { ["reason"] = "Sans titre" }));
        Assert.Equal("notwanted", (await Call(mcp, "set_screen_not_wanted", new() { ["titleId"] = suggestedId, ["reason"] = "Vu le pitch" }))
            .GetProperty("state").GetString());
        Assert.Contains("Pas pour moi", await Error(mcp, "suggest_screen_title", new() { ["titleId"] = suggestedId, ["reason"] = "Encore" }));
        Assert.Single((await Call(mcp, "search_screen_titles", new() { ["state"] = "notwanted" })).GetProperty("items").EnumerateArray());
        Assert.Single((await Call(mcp, "search_screen_titles", new() { ["state"] = "inprogress" })).GetProperty("items").EnumerateArray());

        Assert.Contains("introuvable", await Error(neighbour, "get_screen_title", new() { ["titleId"] = bearId }));
        Assert.Contains("introuvable", await Error(neighbour, "tick_screen_episode", new() { ["titleId"] = bearId, ["season"] = 1, ["episode"] = 6 }));
        Assert.Empty((await Call(neighbour, "search_screen_titles", new() { ["state"] = "any" })).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task The_assistant_gets_compact_answers_light_lists_and_patches_a_title()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();

        // A long series: 3 seasons of 40 titled episodes.
        var created = await CallText(mcp, "create_screen_title", new()
        {
            ["kind"] = "series", ["title"] = "Abbott Elementary", ["year"] = 2021, ["genres"] = new[] { "Comédie" }, ["notes"] = "Mockumentaire",
        });
        var show = JsonDocument.Parse(created).RootElement;
        var id = show.GetProperty("id").GetString();
        Assert.Equal(["created"], show.GetProperty("changed").EnumerateArray().Select(c => c.GetString()));
        foreach (var season in new[] { 1, 2, 3 })
        {
            var filled = await CallText(mcp, "set_screen_episodes", new()
            {
                ["titleId"] = id, ["season"] = season,
                ["episodes"] = Enumerable.Range(1, 40).Select(n => new { number = n, title = $"Un épisode au titre assez long {season}x{n}" }).ToArray(),
            });
            Assert.True(filled.Length < 600, filled);
            Assert.False(JsonDocument.Parse(filled).RootElement.TryGetProperty("seasons", out _), filled);
        }

        // Writes answer a few fields and what changed, whatever the length of the series.
        var ticked = await CallText(mcp, "tick_screen_episode", new() { ["titleId"] = id, ["season"] = 2, ["episode"] = 10, ["upTo"] = true });
        var tick = JsonDocument.Parse(ticked).RootElement;
        Assert.True(ticked.Length < 600, ticked);
        Assert.Equal(("watching", 50, 120), (tick.GetProperty("state").GetString(), tick.GetProperty("episodesSeen").GetInt32(),
            tick.GetProperty("episodesTotal").GetInt32()));
        Assert.Contains("episodesSeen", tick.GetProperty("changed").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(["id", "kind", "title", "year", "state", "production", "summaryFromTmdb", "hasSummary", "publicRatings", "episodesTotal",
            "episodesSeen", "changed"], tick.EnumerateObject().Select(p => p.Name));
        var full = await CallText(mcp, "rate_screen_season", new() { ["titleId"] = id, ["season"] = 1, ["rating"] = 8, ["detail"] = "full" });
        Assert.True(full.Length > 20 * ticked.Length, $"{full.Length} vs {ticked.Length}");
        Assert.Contains("detail", await Error(mcp, "rate_screen_season", new() { ["titleId"] = id, ["season"] = 1, ["detail"] = "tout" }));

        // update_screen_title is a patch: omitted fields stay, clear empties the ones named.
        var patched = await Call(mcp, "update_screen_title", new() { ["titleId"] = id, ["summary"] = "Une école de Philadelphie." });
        Assert.Equal(["summary"], patched.GetProperty("changed").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal((true, false), (patched.GetProperty("hasSummary").GetBoolean(), patched.GetProperty("summaryFromTmdb").GetBoolean()));
        var sheet = await Call(mcp, "get_screen_title", new() { ["titleId"] = id });
        Assert.Equal(("Abbott Elementary", 2021, "Mockumentaire", "Comédie"), (sheet.GetProperty("title").GetString(),
            sheet.GetProperty("year").GetInt32(), sheet.GetProperty("notes").GetString(), sheet.GetProperty("genres")[0].GetString()));
        Assert.True(!sheet.TryGetProperty("seasons", out var none) || none.ValueKind == JsonValueKind.Null);
        patched = await Call(mcp, "update_screen_title", new() { ["titleId"] = id, ["clear"] = new[] { "genres", "notes" }, ["production"] = "ended" });
        Assert.Equal(["production", "genres", "notes"], patched.GetProperty("changed").EnumerateArray().Select(c => c.GetString()));
        Assert.Contains("clear", await Error(mcp, "update_screen_title", new() { ["titleId"] = id, ["clear"] = new[] { "title" } }));

        // get_screen_title: seasons without episodes, or one season with its episodes, or everything.
        var seasons = (await Call(mcp, "get_screen_title", new() { ["titleId"] = id, ["detail"] = "seasons" })).GetProperty("seasons");
        Assert.Equal([(1, 40, 40, (int?)8), (2, 40, 10, null), (3, 40, 0, null)], seasons.EnumerateArray().Select(s => (s.GetProperty("number").GetInt32(),
            s.GetProperty("episodeCount").GetInt32(), s.GetProperty("seen").GetInt32(),
            s.TryGetProperty("rating", out var rating) ? rating.GetInt32() : (int?)null)));
        Assert.All(seasons.EnumerateArray(), s => Assert.True(!s.TryGetProperty("episodes", out var e) || e.ValueKind == JsonValueKind.Null));
        var second = Assert.Single((await Call(mcp, "get_screen_title", new() { ["titleId"] = id, ["season"] = 2 })).GetProperty("seasons").EnumerateArray());
        Assert.Equal(40, second.GetProperty("episodes").GetArrayLength());
        Assert.Equal(120, (await Call(mcp, "get_screen_title", new() { ["titleId"] = id, ["detail"] = "full" })).GetProperty("seasons")
            .EnumerateArray().Sum(s => s.GetProperty("episodes").GetArrayLength()));
        Assert.Contains("Saison 9", await Error(mcp, "get_screen_title", new() { ["titleId"] = id, ["season"] = 9 }));

        // The search answers light rows by page, with a total and filters on what is missing.
        for (var n = 1; n <= 30; n++)
            await Call(mcp, "create_screen_title", new() { ["kind"] = "film", ["title"] = $"Film {n:00}", ["genres"] = new[] { "Drame" } });
        var page = await CallText(mcp, "search_screen_titles", new() { ["state"] = "any", ["limit"] = 10, ["offset"] = 10 });
        var listed = JsonDocument.Parse(page).RootElement;
        Assert.Equal((31, 10, 20), (listed.GetProperty("total").GetInt32(), listed.GetProperty("items").GetArrayLength(),
            listed.GetProperty("nextOffset").GetInt32()));
        Assert.True(page.Length < 10 * 350, page);
        foreach (var field in new[] { "seasons", "viewings", "profiles", "summary\"" }) Assert.DoesNotContain($"\"{field}", page);
        var last = await Call(mcp, "search_screen_titles", new() { ["state"] = "any", ["limit"] = 10, ["offset"] = 30 });
        Assert.Equal((1, false), (last.GetProperty("items").GetArrayLength(), last.TryGetProperty("nextOffset", out _)));
        var written = await Call(mcp, "search_screen_titles", new() { ["state"] = "any", ["missingSummary"] = false });
        Assert.Equal("Abbott Elementary", Assert.Single(written.GetProperty("items").EnumerateArray()).GetProperty("title").GetString());
        Assert.Equal(30, (await Call(mcp, "search_screen_titles", new() { ["missingSummary"] = true })).GetProperty("total").GetInt32());
        Assert.Equal(31, (await Call(mcp, "search_screen_titles", new() { ["missingTmdbId"] = true })).GetProperty("total").GetInt32());
        var fullPage = await Call(mcp, "search_screen_titles", new() { ["query"] = "abbott", ["detail"] = "full" });
        Assert.Equal(3, Assert.Single(fullPage.GetProperty("items").EnumerateArray()).GetProperty("seasons").GetArrayLength());
    }

    [Fact]
    public async Task The_assistant_refreshes_the_ratings_and_summaries_of_several_titles_at_once()
    {
        var ratings = new FakeRatings();
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPublicRatingsSource>(ratings).AddSingleton<IRemoteImageSource, FakePosters>();
            services.Remove(services.Single(d => d.ImplementationType == typeof(PublicRatingsRefresher)));
        }));
        await using var mcp = await app.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await app.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        var ids = new List<string>();
        foreach (var name in new[] { "Le Stratagème phénicien", "Dune", "Coco" })
            ids.Add((await Call(mcp, "create_screen_title", new() { ["kind"] = "film", ["title"] = name })).GetProperty("id").GetString()!);

        // Checked at creation: skipped unless forced; an id of another household is not found.
        var stranger = Guid.NewGuid().ToString();
        var lines = await Call(mcp, "refresh_screen_titles_batch", new() { ["titleIds"] = new[] { ids[0], ids[1], stranger } });
        Assert.Equal(["skipped", "skipped", "notfound"], lines.EnumerateArray().Select(l => l.GetProperty("status").GetString()));
        var asked = ratings.Asked.Count;
        lines = await Call(mcp, "refresh_screen_titles_batch", new() { ["titleIds"] = ids, ["force"] = true });
        Assert.All(lines.EnumerateArray(), l => Assert.Equal(("ok", 976893), (l.GetProperty("status").GetString(), l.GetProperty("tmdbIdUsed").GetInt32())));
        Assert.Equal(asked + 3, ratings.Asked.Count);
        Assert.True(lines.GetRawText().Length < 3 * 250, lines.GetRawText());

        // A summary written then removed goes back to TMDB's at once; onlyMissingSummary skips titles that have one.
        await Call(mcp, "update_screen_title", new() { ["titleId"] = ids[0], ["summary"] = "Un magnat et sa fille." });
        var back = await Call(mcp, "update_screen_title", new() { ["titleId"] = ids[0], ["summary"] = "" });
        Assert.Equal((true, true), (back.GetProperty("hasSummary").GetBoolean(), back.GetProperty("summaryFromTmdb").GetBoolean()));
        Assert.Empty((await Call(mcp, "refresh_screen_titles_batch", new() { ["onlyMissingSummary"] = true, ["force"] = true })).EnumerateArray());
        Assert.Equal(3, (await Call(mcp, "refresh_screen_titles_batch", new() { ["force"] = true })).GetArrayLength());
        Assert.Empty((await Call(neighbour, "refresh_screen_titles_batch", new() { ["force"] = true })).EnumerateArray());
        Assert.Contains("50", await Error(mcp, "refresh_screen_titles_batch", new()
        {
            ["titleIds"] = Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray(),
        }));
    }

    [Fact]
    public async Task The_read_contract_reads_series_in_progress_films_to_watch_and_what_was_seen_in_one_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var clientA = factory.CreateClient().AsUser(Guid.NewGuid());
        using var clientB = factory.CreateClient().AsUser(Guid.NewGuid());
        var show = await Read<ScreenTitleDto>(await Create(clientA, "series", "Shōgun"));
        show = await Read<ScreenTitleDto>(await clientA.PostAsJsonAsync($"{Titles}/{show.Id}/seasons", new ScreenSeasonCreateRequest(10)));
        show = await Read<ScreenTitleDto>(await clientA.PostAsJsonAsync($"{Titles}/{show.Id}/episodes/{Episode(show, 1, 2)}/tick",
            new ScreenTickRequest(null, UpTo: true)));
        var film = await Read<ScreenTitleDto>(await Create(clientA, "film", "Perfect Days", duration: 124));
        var seen = await Read<ScreenTitleDto>(await Create(clientA, "film", "Past Lives"));
        await Read<ScreenTitleDto>(await clientA.PostAsJsonAsync($"{Titles}/{seen.Id}/finish", new ScreenFinishRequest(null, 7, null)));
        await Read<ScreenTitleDto>(await Create(clientB, "film", "Autre foyer"));

        Guid household;
        await using (var db = factory.CreateDbContext())
            household = await db.ScreenTitles.Where(t => t.Id == show.Id).Select(t => t.HouseholdId).SingleAsync();
        using var scope = factory.Services.CreateScope();
        var contract = scope.ServiceProvider.GetRequiredService<ScreenReadContract>();
        var today = contract.Today();

        var series = Assert.Single(await contract.SeriesInProgressAsync(household, CancellationToken.None));
        Assert.Equal((show.Id, 1, 3, 2, 10), (series.TitleId, series.NextSeason!.Value, series.NextEpisode!.Value, series.EpisodesSeen, series.EpisodesTotal));
        var toWatch = Assert.Single(await contract.FilmsToWatchAsync(household, CancellationToken.None));
        Assert.Equal((film.Id, 124), (toWatch.TitleId, toWatch.DurationMinutes!.Value));
        Assert.Equal([film.Profiles[0].MemberProfileId], toWatch.ToWatchBy);
        var day = await contract.SeenAsync(household, today, today, CancellationToken.None);
        Assert.Equal(3, day.Count);
        var viewing = day.Single(s => s.Kind == "viewing");
        Assert.Equal((seen.Id, "watched", 7), (viewing.TitleId, viewing.Outcome, viewing.Rating!.Value));
        Assert.Equal([1, 2], day.Where(s => s.Kind == "episode").Select(s => s.Episode!.Value));
    }

    private static async Task<Guid> Profile(HttpClient client, string name) =>
        (await Read<JsonElement>(await client.PostAsJsonAsync("/api/households/profiles/", new { displayName = name, portionCoefficient = 0.5m })))
            .GetProperty("id").GetGuid();

    [Fact]
    public async Task Each_profile_sees_films_with_its_own_rating_and_the_kids_tab_lists_what_the_children_have_not_seen()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var dune = await Read<ScreenTitleDto>(await Create(client, "film", "Dune"));
        var me = dune.Profiles.Single().MemberProfileId;
        var mia = await Profile(client, "Mia");
        var leo = await Profile(client, "Léo");
        var coco = await Read<ScreenTitleDto>(await Create(client, "film", "Coco"));
        var nemo = await Read<ScreenTitleDto>(await Create(client, "film", "Le Monde de Nemo"));
        await Read<ScreenTitleDto>(await Create(client, "series", "Bluey"));
        await Read<ScreenTitleDto>(await Create(client, "film", "Saw", "notwanted"));

        // Seen together: one viewing, each profile with their own rating and review.
        coco = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{coco.Id}/finish", new ScreenFinishRequest(null,
            Viewers: [new ScreenViewerRequest(me, 8), new ScreenViewerRequest(mia, 10, "Trop bien")])));
        Assert.Equal(("watched", 8), (coco.State, coco.LastRating!.Value));
        Assert.Equal([(me, 8), (mia, 10)], coco.Viewings.Single().Viewers.Select(v => (v.MemberProfileId, v.Rating!.Value)));
        Assert.Equal([(me, "watched", true), (mia, "watched", true), (leo, "towatch", false)],
            coco.Profiles.Select(p => (p.MemberProfileId, p.State, p.Seen)));

        // The children watched Nemo without me: my state does not change.
        nemo = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{nemo.Id}/seen", new ScreenProfilesRequest([mia, leo])));
        Assert.Equal(("towatch", 0), (nemo.State, nemo.WatchCount));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Titles}/{nemo.Id}/seen",
            new ScreenProfilesRequest([mia]))).StatusCode);

        async Task<List<string>> Names(string query) =>
            (await client.GetFromJsonAsync<List<ScreenTitleDto>>($"{Titles}{query}"))!.Select(t => t.Title).ToList();
        Assert.Equal(["Coco", "Dune"], await Names("?state=kids"));
        Assert.Equal(["Bluey", "Dune", "Le Monde de Nemo"], await Names("?state=towatch"));
        Assert.Equal(["Coco"], await Names("?state=watched"));

        // Undoing Léo's « Vu » puts Nemo back in the kids tab; Léo then sees Coco too.
        nemo = await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{nemo.Id}/unseen", new ScreenProfilesRequest([leo])));
        Assert.Equal([mia], nemo.Viewings.Single().Viewers.Select(v => v.MemberProfileId));
        await Read<ScreenTitleDto>(await client.PostAsJsonAsync($"{Titles}/{coco.Id}/seen", new ScreenProfilesRequest([leo])));
        Assert.Equal(["Dune", "Le Monde de Nemo"], await Names("?state=kids"));

        // A viewing's viewers are corrected as a whole; a suggestion names its profiles.
        var viewing = coco.Viewings.Single();
        coco = await Read<ScreenTitleDto>(await client.PutAsJsonAsync($"{Titles}/{coco.Id}/viewings/{viewing.Id}",
            new ScreenViewingUpdateRequest(viewing.StartedOn, viewing.FinishedOn, null, [new ScreenViewerRequest(me, 9)])));
        Assert.Equal((9, false), (coco.LastRating!.Value, coco.Profiles.Single(p => p.MemberProfileId == mia).Seen));
        var cars = await Read<ScreenTitleDto>(await client.PostAsJsonAsync(Titles,
            new ScreenTitleCreateRequest("film", "Cars", State: "suggested", SuggestionReason: "Pour les enfants.", ProfileIds: [leo, mia])));
        Assert.Equal([mia, leo], cars.SuggestedFor);
        Assert.DoesNotContain("Cars", await Names("?state=kids"));
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = Text(result);
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<string> CallText(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        Assert.True(result.IsError != true, $"{tool} failed: {Text(result)}");
        return Text(result);
    }

    private static async Task<string> Error(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        Assert.True(result.IsError, $"{tool} should have failed: {Text(result)}");
        return Text(result);
    }

    private static Dictionary<string, object?> Json(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));

    private static string Text(CallToolResult result) =>
        string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
