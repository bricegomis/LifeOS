using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.VideoGames;
using LifeOS.Infrastructure.Files;
using LifeOS.Application.VideoGames;
using LifeOS.Domain.VideoGames;
using Microsoft.AspNetCore.TestHost;
using LifeOS.Application.VideoGames.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0042: the household's video game library, rated per profile, play time and progress, and the read contract.</summary>
[Collection(PostgresCollection.Name)]
public sealed class VideoGamesTests(PostgresContainerFixture postgres)
{
    private const string Games = "/api/video-games/games";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<VideoGameDto> Create(HttpClient client, string title, string? state = null, List<string>? platforms = null,
        List<string>? genres = null, List<string>? modes = null, int? pegi = null) =>
        await Read<VideoGameDto>(await client.PostAsJsonAsync(Games, new VideoGameCreateRequest(title, state, Platforms: platforms, Genres: genres,
            Modes: modes, Pegi: pegi)));

    private static async Task<Guid> Profile(HttpClient client, string name) =>
        (await Read<JsonElement>(await client.PostAsJsonAsync("/api/households/profiles/", new { displayName = name, portionCoefficient = 0.5m })))
            .GetProperty("id").GetGuid();

    private static Task<List<VideoGameDto>> List(HttpClient client, string query = "") =>
        client.GetFromJsonAsync<List<VideoGameDto>>($"{Games}?{query}")!;

    private static async Task<VideoGameDto> Post(HttpClient client, Guid id, string action, object? body = null) =>
        await Read<VideoGameDto>(body is null ? await client.PostAsync($"{Games}/{id}/{action}", null)
            : await client.PostAsJsonAsync($"{Games}/{id}/{action}", body));

    [Fact]
    public async Task Games_move_between_states_and_the_search_filters_them()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());

        var zelda = await Create(client, "Zelda : Tears of the Kingdom", platforms: ["switch"], genres: ["Aventure"], modes: ["solo"], pegi: 12);
        var kart = await Create(client, "Mario Kart 8", platforms: ["switch"], genres: ["Course"], modes: ["coop-local", "versus-local"], pegi: 3);
        var wanted = await Create(client, "Split Fiction", "wanted", ["ps5", "pc"], modes: ["coop-online"], pegi: 12);
        Assert.Equal("toplay", zelda.State);
        Assert.Equal(["pc", "ps5"], wanted.Platforms);

        // Search: state, text without accents, platform, genre, coop, PEGI.
        Assert.Equal(2, (await List(client)).Count);
        Assert.Single(await List(client, "q=tears"));
        Assert.Equal("Mario Kart 8", Assert.Single(await List(client, "platform=switch&mode=coop")).Title);
        Assert.Equal("Split Fiction", Assert.Single(await List(client, "state=wanted&mode=coop")).Title);
        Assert.Equal("Mario Kart 8", Assert.Single(await List(client, "genre=course")).Title);
        Assert.Equal("Mario Kart 8", Assert.Single(await List(client, "pegi=3")).Title);
        Assert.Equal(3, (await List(client, "state=any")).Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Games}?state=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Games}?platform=atari")).StatusCode);
        Assert.Equal(["Aventure", "Course"], await client.GetFromJsonAsync<List<string>>("/api/video-games/genres"));

        // To play → playing → dropped → playing → done; play time only for a game of the library.
        zelda = await Post(client, zelda.Id, "start");
        Assert.Equal(("playing", 0), (zelda.State, zelda.Progress));
        zelda = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{zelda.Id}/progress",
            new VideoGameProgressRequest(142.5m, 65, new DateOnly(2026, 12, 19))));
        Assert.Equal((142.5m, 65), (zelda.HoursPlayed, zelda.Progress));
        zelda = await Post(client, zelda.Id, "drop", new VideoGameReasonRequest("Trop long"));
        Assert.Equal(("dropped", "Trop long"), (zelda.State, zelda.DroppedReason));
        zelda = await Post(client, zelda.Id, "start");
        zelda = await Post(client, zelda.Id, "finish");
        Assert.Equal(("done", 100), (zelda.State, zelda.Progress));
        Assert.Single(zelda.FinishedOn);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Games}/{zelda.Id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{zelda.Id}/not-wanted", new VideoGameReasonRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{wanted.Id}/progress",
            new VideoGameProgressRequest(1, 1, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{kart.Id}/progress",
            new VideoGameProgressRequest(1, 101, null))).StatusCode);

        // Wanted: very wanted first, then « Je l'ai ».
        wanted = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{wanted.Id}/very-wanted", new VideoGameVeryWantedRequest(true)));
        Assert.True(wanted.VeryWanted);
        wanted = await Post(client, wanted.Id, "to-play");
        Assert.Equal(("toplay", false), (wanted.State, wanted.VeryWanted));

        // The card keeps its state and play time when edited.
        var edited = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{zelda.Id}",
            new VideoGameRequest("Zelda TOTK", 2023, "Nintendo EPD", "Nintendo", ["switch"], ["Aventure"], 1, 1, ["solo"], 12)));
        Assert.Equal(("Zelda TOTK", "done", 142.5m), (edited.Title, edited.State, edited.HoursPlayed));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{zelda.Id}",
            new VideoGameRequest("Zelda", Platforms: ["atari"]))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Games}/{kart.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Games}/{kart.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_suggestion_is_accepted_into_wishes_or_set_aside()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var kirby = await Read<VideoGameDto>(await client.PostAsJsonAsync(Games,
            new VideoGameCreateRequest("Kirby", "suggested", SuggestionReason: "Coop à deux, PEGI 3.")));
        Assert.Equal(("suggested", "Coop à deux, PEGI 3."), (kirby.State, kirby.SuggestionReason));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Games, new VideoGameCreateRequest("Sans raison", "suggested"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{kirby.Id}/ratings/{kirby.Ratings[0].MemberProfileId}",
            new VideoGameRatingRequest(8, null))).StatusCode);
        Assert.Single(await List(client, "state=suggested"));

        kirby = await Post(client, kirby.Id, "accept");
        Assert.Equal(("wanted", "Coop à deux, PEGI 3."), (kirby.State, kirby.SuggestionReason));
        kirby = await Post(client, kirby.Id, "suggestion", new VideoGameSuggestionRequest("Mia le réclame."));
        Assert.Equal("suggested", kirby.State);
        kirby = await Post(client, kirby.Id, "not-wanted", new VideoGameReasonRequest("Trop enfantin"));
        Assert.Equal(("notwanted", "Trop enfantin"), (kirby.State, kirby.NotWantedReason));
    }

    [Fact]
    public async Task Every_profile_rates_and_loved_by_all_needs_each_of_them()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var game = await Create(client, "Stardew Valley");
        var me = Assert.Single(game.Ratings).MemberProfileId;
        var mia = await Profile(client, "Mia");
        var foreign = await Profile(other, "Ailleurs");

        game = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{me}", new VideoGameRatingRequest(8, null)));
        Assert.Equal([8, null], game.Ratings.Select(r => r.Rating));
        Assert.False(game.LovedByAll);
        game = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{mia}", new VideoGameRatingRequest(0, "Ennuyeux")));
        Assert.Equal(4m, game.Mean);
        game = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{mia}", new VideoGameRatingRequest(9, null)));
        Assert.True(game.LovedByAll);
        Assert.Single(await List(client, "loved=true"));
        game = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{mia}", new VideoGameRatingRequest(null, null)));
        Assert.Equal((8m, (int?)null), (game.Mean, game.Ratings[1].Rating));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{foreign}", new VideoGameRatingRequest(5, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{game.Id}/ratings/{me}", new VideoGameRatingRequest(11, null))).StatusCode);
    }

    [Fact]
    public async Task Games_ratings_and_covers_stay_in_their_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var hades = await Create(client, "Hades", genres: ["Roguelike"]);
        var me = hades.Ratings[0].MemberProfileId;

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(png);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "jaquette.png");
        Assert.True((await Read<VideoGameDto>(await client.PutAsync($"{Games}/{hades.Id}/image", form))).HasImage);
        using (var read = await client.GetAsync($"{Games}/{hades.Id}/image"))
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Games}/{hades.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Games}/{hades.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Games}/{hades.Id}", new VideoGameRequest("Piratage"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"{Games}/{hades.Id}/start", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Games}/{hades.Id}/ratings/{me}", new VideoGameRatingRequest(1, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Games}/{hades.Id}")).StatusCode);
        Assert.Empty(await List(other, "state=any"));
        Assert.Empty((await other.GetFromJsonAsync<List<string>>("/api/video-games/genres"))!);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Games}/{hades.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Games}/{hades.Id}/image")).StatusCode);
    }

    [Fact]
    public async Task The_read_contract_lists_the_games_to_play_and_the_suggestions_of_one_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var clientA = factory.CreateClient().AsUser(Guid.NewGuid());
        using var clientB = factory.CreateClient().AsUser(Guid.NewGuid());
        var kart = await Create(clientA, "Mario Kart 8", platforms: ["switch"], modes: ["coop-local"], pegi: 3);
        await Read<VideoGameDto>(await clientA.PutAsJsonAsync($"{Games}/{kart.Id}/ratings/{kart.Ratings[0].MemberProfileId}", new VideoGameRatingRequest(9, null)));
        var celeste = await Create(clientA, "Celeste");
        await Post(clientA, celeste.Id, "start");
        await Create(clientA, "Split Fiction", "wanted");
        await Read<VideoGameDto>(await clientA.PostAsJsonAsync(Games, new VideoGameCreateRequest("Kirby", "suggested", SuggestionReason: "Coop.")));
        await Create(clientB, "Autre foyer");

        Guid household;
        await using (var db = factory.CreateDbContext())
            household = await db.VideoGames.Where(g => g.Id == kart.Id).Select(g => g.HouseholdId).SingleAsync();
        using var scope = factory.Services.CreateScope();
        var contract = scope.ServiceProvider.GetRequiredService<VideoGamesReadContract>();
        var toPlay = await contract.GamesToPlayAsync(household, default);
        Assert.Equal(["Celeste", "Mario Kart 8"], toPlay.Select(g => g.Title));
        Assert.Equal((true, false), (toPlay[0].Playing, toPlay[1].Playing));
        Assert.Equal((9m, 3, "coop-local"), (toPlay[1].Mean!.Value, toPlay[1].Pegi!.Value, Assert.Single(toPlay[1].Modes)));
        Assert.Equal(1, await contract.SuggestionCountAsync(household, default));
    }

    private sealed class FakeIgdb : IIgdbSource
    {
        public List<IgdbQuery> Asked { get; } = [];
        public bool Down { get; set; }
        public bool Enabled => true;

        public Task<IgdbAnswer> LookupAsync(IgdbQuery query, CancellationToken ct)
        {
            Asked.Add(query);
            if (Down) throw new HttpRequestException("api.igdb.com answered 503.");
            if (query.Slug == "inconnu") return Task.FromResult(new IgdbAnswer(IgdbFacts.NotFound, null));
            var id = query.IgdbId ?? (query.Slug is null ? 113112 : 42);
            return Task.FromResult(new IgdbAnswer(
                new IgdbFacts(id, $"https://www.igdb.com/games/g{id}", id == 113112 ? 88 : 70, 1200, 93, 2020, "Supergiant Games", "Supergiant Games",
                    ["Roguelike"], ["pc", "switch"], ["solo"], 1, 1, "Fuis les Enfers."),
                "https://images.igdb.com/igdb/image/upload/t_cover_big/co2i1c.jpg"));
        }
    }

    private sealed class FakeCovers : IRemoteImageSource
    {
        public Task<DownloadedImage> DownloadAsync(string url, CancellationToken ct) =>
            Task.FromResult(new DownloadedImage([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 1], "image/png"));
    }

    [Fact]
    public async Task IGDB_is_asked_at_creation_fills_empty_fields_and_a_wrong_match_is_fixed_by_its_page()
    {
        var igdb = new FakeIgdb();
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IIgdbSource>(igdb).AddSingleton<IRemoteImageSource, FakeCovers>();
            services.Remove(services.Single(d => d.ImplementationType == typeof(IgdbRefresher)));
        }));
        using var client = app.CreateClient().AsUser(Guid.NewGuid());

        var hades = await Create(client, "Hades", platforms: ["ps5"]);
        Assert.Equal(new IgdbQuery("Hades", null), Assert.Single(igdb.Asked));
        Assert.Equal((113112, 88, 93), (hades.Igdb.Id, hades.Igdb.Rating, hades.Igdb.CriticRating));
        Assert.Equal("https://www.igdb.com/games/g113112", hades.Igdb.Url);
        Assert.Equal(["ps5"], hades.Platforms);
        Assert.Equal((2020, "Supergiant Games", "Fuis les Enfers."), (hades.Year, hades.Developer, hades.Description));
        Assert.Equal(["Roguelike"], hades.Genres);
        Assert.True(hades.HasImage);
        Assert.NotNull(hades.Igdb.CheckedAt);

        // Fixed by the page of the right game, then by its number; a page IGDB does not know is refused.
        var fixedBySlug = await Read<VideoGameDto>(await client.PostAsJsonAsync($"{Games}/{hades.Id}/igdb", new VideoGameIgdbRequest("https://www.igdb.com/games/hades-ii")));
        Assert.Equal(42, fixedBySlug.Igdb.Id);
        Assert.Equal("hades-ii", igdb.Asked.Last().Slug);
        var byNumber = await Read<VideoGameDto>(await client.PostAsJsonAsync($"{Games}/{hades.Id}/igdb", new VideoGameIgdbRequest("113112")));
        Assert.Equal(113112, byNumber.Igdb.Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{hades.Id}/igdb", new VideoGameIgdbRequest("igdb.com/games/inconnu"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{hades.Id}/igdb", new VideoGameIgdbRequest("pas une adresse"))).StatusCode);

        // A rename forgets the match and looks up again.
        var renamed = await Read<VideoGameDto>(await client.PutAsJsonAsync($"{Games}/{hades.Id}", new VideoGameRequest("Hades II")));
        Assert.Equal("Hades II", igdb.Asked.Last().Title);
        Assert.Equal(113112, renamed.Igdb.Id);
    }

    [Fact]
    public async Task A_game_added_while_IGDB_is_down_is_looked_up_by_the_background_refresh()
    {
        var igdb = new FakeIgdb { Down = true };
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IIgdbSource>(igdb).AddSingleton<IRemoteImageSource, FakeCovers>();
            services.Remove(services.Single(d => d.ImplementationType == typeof(IgdbRefresher)));
        }));
        using var client = app.CreateClient().AsUser(Guid.NewGuid());

        var celeste = await Create(client, "Celeste");
        Assert.Null(celeste.Igdb.CheckedAt);
        igdb.Down = false;
        using (var scope = app.Services.CreateScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<VideoGameLibrary>().RefreshDueIgdbAsync(30, TimeSpan.FromDays(30), default) >= 1);
        var after = await client.GetFromJsonAsync<VideoGameDto>($"{Games}/{celeste.Id}");
        Assert.Equal(113112, after!.Igdb.Id);
        Assert.NotNull(after.Igdb.CheckedAt);
    }

    [Fact]
    public async Task The_assistant_adds_rates_plays_and_suggests_in_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();

        var tools = (await mcp.ListToolsAsync()).Select(tool => tool.Name).ToList();
        Assert.Contains("suggest_video_game", tools);
        Assert.Contains("rate_video_game", tools);
        Assert.DoesNotContain(tools, t => t.StartsWith("delete_video_game", StringComparison.Ordinal));

        var hades = await Call(mcp, "create_video_game", new()
        {
            ["title"] = "Hades", ["platforms"] = new[] { "switch" }, ["genres"] = new[] { "Roguelike" }, ["modes"] = new[] { "solo" }, ["pegi"] = 12,
        });
        var id = hades.GetProperty("id").GetString();
        Assert.Equal("toplay", hades.GetProperty("state").GetString());
        var profile = hades.GetProperty("ratings")[0].GetProperty("memberProfileId").GetString();
        var rated = await Call(mcp, "rate_video_game", new() { ["gameId"] = id, ["memberProfileId"] = profile, ["rating"] = 9 });
        Assert.Equal(9m, rated.GetProperty("mean").GetDecimal());
        Assert.Single((await Call(mcp, "search_video_games", new() { ["platform"] = "switch", ["pegi"] = 12 })).EnumerateArray());

        var playing = await Call(mcp, "set_video_game_state", new() { ["gameId"] = id, ["state"] = "playing", ["hours"] = 12.5, ["progress"] = 40 });
        Assert.Equal("playing", playing.GetProperty("state").GetString());
        Assert.Equal(40, playing.GetProperty("progress").GetInt32());
        var done = await Call(mcp, "set_video_game_state", new() { ["gameId"] = id, ["state"] = "done" });
        Assert.Equal(("done", 100), (done.GetProperty("state").GetString(), done.GetProperty("progress").GetInt32()));

        var suggested = await Call(mcp, "suggest_video_game", new() { ["title"] = "Celeste", ["reason"] = "Tu as aimé Hades.", ["platforms"] = new[] { "switch" } });
        Assert.Equal("suggested", suggested.GetProperty("state").GetString());
        var suggestedId = suggested.GetProperty("id").GetString();
        await Error(mcp, "rate_video_game", new() { ["gameId"] = suggestedId, ["memberProfileId"] = profile, ["rating"] = 5 });
        var accepted = await Call(mcp, "accept_video_game_suggestion", new() { ["gameId"] = suggestedId });
        Assert.Equal(("wanted", "Tu as aimé Hades."), (accepted.GetProperty("state").GetString(), accepted.GetProperty("suggestionReason").GetString()));
        await Error(mcp, "suggest_video_game", new() { ["reason"] = "Sans titre" });

        Assert.Contains("introuvable", await Error(neighbour, "get_video_game", new() { ["gameId"] = id }));
        Assert.Contains("introuvable", await Error(neighbour, "rate_video_game", new() { ["gameId"] = id, ["memberProfileId"] = profile, ["rating"] = 1 }));
        Assert.Empty((await Call(neighbour, "search_video_games", new() { ["state"] = "any" })).EnumerateArray());
    }

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        var text = Text(result);
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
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
