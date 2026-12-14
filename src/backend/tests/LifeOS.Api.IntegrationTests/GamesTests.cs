using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Games;
using LifeOS.Application.Games;
using LifeOS.Application.Games.Contracts;
using LifeOS.Domain.Games;
using LifeOS.Infrastructure.Files;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0029: the household's board game library, rated per profile, its BoardGameGeek rating, tools and read contract.</summary>
[Collection(PostgresCollection.Name)]
public sealed class GamesTests(PostgresContainerFixture postgres)
{
    private const string Games = "/api/games/board-games";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<BoardGameDto> Create(HttpClient client, string name, string? state = null, Guid? baseGameId = null,
        int? minPlayers = null, int? maxPlayers = null, int? minMinutes = null, int? maxMinutes = null, int? minAge = null,
        List<string>? categories = null) =>
        await Read<BoardGameDto>(await client.PostAsJsonAsync(Games, new BoardGameCreateRequest(name, state, baseGameId, minPlayers, maxPlayers,
            minMinutes, maxMinutes, minAge, Categories: categories)));

    private static async Task<Guid> Profile(HttpClient client, string name) =>
        (await Read<JsonElement>(await client.PostAsJsonAsync("/api/households/profiles/", new { displayName = name, portionCoefficient = 0.5m })))
            .GetProperty("id").GetGuid();

    private static Task<List<BoardGameDto>> List(HttpClient client, string query = "") =>
        client.GetFromJsonAsync<List<BoardGameDto>>($"{Games}?{query}")!;

    private sealed class FakeBgg : IBoardGameGeekSource
    {
        public List<BggQuery> Asked { get; } = [];
        public bool Enabled => true;
        public bool Down { get; set; }

        public Task<BggAnswer> LookupAsync(BggQuery query, CancellationToken ct)
        {
            Asked.Add(query);
            if (Down) throw new HttpRequestException("boardgamegeek.com answered 503.");
            var id = query.BggId ?? 230802;
            if (id == 999) return Task.FromResult(new BggAnswer(BggFacts.NotFound, null));
            return Task.FromResult(new BggAnswer(
                new BggFacts(id, id == 230802 ? 7.76m : 7.1m, 120000, 70, 2, 4, 30, 45, 8, 2017, "Michael Kiesling", "Plan B Games"),
                "https://cf.geekdo-images.com/box.jpg"));
        }
    }

    private sealed class FakeImages : IRemoteImageSource
    {
        public Task<DownloadedImage> DownloadAsync(string url, CancellationToken ct) =>
            Task.FromResult(new DownloadedImage([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 1], "image/png"));
    }

    [Fact]
    public async Task Games_move_between_states_and_extensions_show_alone_only_when_their_state_differs()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());

        var carcassonne = await Create(client, "Carcassonne", minPlayers: 2, maxPlayers: 5, minMinutes: 35, maxMinutes: 35, minAge: 7,
            categories: ["Placement de tuiles", "Famille"]);
        var inns = await Create(client, "Auberges et Cathédrales", baseGameId: carcassonne.Id);
        var river = await Create(client, "La Rivière", "wanted", carcassonne.Id);
        Assert.Equal("Carcassonne", inns.BaseGameName);
        Assert.Equal(400, (int)(await client.PostAsJsonAsync(Games, new BoardGameCreateRequest("Sous-extension", BaseGameId: inns.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{carcassonne.Id}",
            new BoardGameRequest("Carcassonne", BaseGameId: river.Id))).StatusCode);

        // At home: Carcassonne with its extension inside; the wanted extension is in the wanted tab.
        var home = await List(client);
        var shown = Assert.Single(home);
        Assert.Equal(["Auberges et Cathédrales", "La Rivière"], shown.Extensions.Select(e => e.Name));
        Assert.Equal("La Rivière", Assert.Single(await List(client, "state=wanted")).Name);
        Assert.Single(await List(client, "q=auberges"));
        Assert.Equal(3, (await List(client, "state=any")).Count);

        // States: wanted → home, home → gone → home; not wanted refused at home.
        var wingspan = await Create(client, "Wingspan", "wanted");
        wingspan = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{wingspan.Id}/very-wanted", new BoardGameVeryWantedRequest(true)));
        Assert.True(wingspan.VeryWanted);
        Assert.Equal("Wingspan", (await List(client, "state=wanted"))[0].Name);
        wingspan = await Read<BoardGameDto>(await client.PostAsync($"{Games}/{wingspan.Id}/home", null));
        Assert.Equal(("home", false), (wingspan.State, wingspan.VeryWanted));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{wingspan.Id}/not-wanted",
            new BoardGameReasonRequest(null))).StatusCode);
        var gone = await Read<BoardGameDto>(await client.PostAsJsonAsync($"{Games}/{wingspan.Id}/gone",
            new BoardGameGoneRequest(new DateOnly(2026, 10, 1), "Donné")));
        Assert.Equal(("gone", "Donné"), (gone.State, gone.GoneReason));
        var monopoly = await Create(client, "Monopoly", "notwanted");
        Assert.Single(await List(client, "state=notwanted"));
        monopoly = await Read<BoardGameDto>(await client.PostAsync($"{Games}/{monopoly.Id}/wanted", null));
        Assert.Equal("wanted", monopoly.State);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Games}?state=nope")).StatusCode);

        // Filters: players, duration, age, category.
        Assert.Single(await List(client, "players=5"));
        Assert.Empty(await List(client, "players=6"));
        Assert.Single(await List(client, "maxMinutes=60&age=8"));
        Assert.Empty(await List(client, "maxMinutes=30"));
        Assert.Empty(await List(client, "age=6"));
        Assert.Single(await List(client, "category=famille"));
        Assert.Equal(["Famille", "Placement de tuiles"], await client.GetFromJsonAsync<List<string>>("/api/games/categories"));

        // Deleting a base game deletes its extensions.
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Games}/{carcassonne.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Games}/{inns.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Games}/{river.Id}")).StatusCode);
    }

    [Fact]
    public async Task Every_profile_rates_and_loved_by_all_needs_each_of_them()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var skyjo = await Create(client, "Skyjo");
        var me = Assert.Single(skyjo.Ratings).MemberProfileId;
        var mia = await Profile(client, "Mia");
        var foreign = await Profile(other, "Ailleurs");

        skyjo = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{me}", new BoardGameRatingRequest(8, null)));
        Assert.Equal([8, null], skyjo.Ratings.Select(r => r.Rating));
        Assert.Equal("Mia", skyjo.Ratings[1].ProfileName);
        Assert.False(skyjo.LovedByAll);
        skyjo = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{mia}", new BoardGameRatingRequest(0, "Trop de hasard")));
        Assert.Equal(4m, skyjo.Mean);
        skyjo = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{mia}", new BoardGameRatingRequest(9, null)));
        Assert.True(skyjo.LovedByAll);
        Assert.Single(await List(client, "loved=true"));
        skyjo = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{mia}", new BoardGameRatingRequest(null, null)));
        Assert.Equal((8m, (int?)null), (skyjo.Mean, skyjo.Ratings[1].Rating));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{foreign}",
            new BoardGameRatingRequest(5, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{Games}/{skyjo.Id}/ratings/{me}",
            new BoardGameRatingRequest(11, null))).StatusCode);
    }

    [Fact]
    public async Task BoardGameGeek_is_asked_at_creation_fills_empty_fields_and_a_wrong_match_is_fixed_by_its_page()
    {
        var bgg = new FakeBgg();
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IBoardGameGeekSource>(bgg).AddSingleton<IRemoteImageSource, FakeImages>();
            services.Remove(services.Single(d => d.ImplementationType == typeof(BggRefresher)));
        }));
        using var client = app.CreateClient().AsUser(Guid.NewGuid());

        var azul = await Create(client, "Azul", minPlayers: 3, maxPlayers: 4);
        Assert.Equal(new BggQuery("Azul", false, null), Assert.Single(bgg.Asked));
        Assert.Equal((230802, 7.8m, 70), (azul.Bgg.Id, azul.Bgg.Rating, azul.Bgg.Rank));
        Assert.Equal("https://boardgamegeek.com/boardgame/230802", azul.Bgg.Url);
        Assert.Equal((3, 30, "Michael Kiesling"), (azul.MinPlayers, azul.MinMinutes, azul.Authors));
        Assert.True(azul.HasImage);
        Assert.NotNull(azul.Bgg.CheckedAt);

        var extension = await Create(client, "Pavillon d'été", baseGameId: azul.Id);
        Assert.True(bgg.Asked[^1].IsExtension);
        Assert.StartsWith("https://boardgamegeek.com/boardgameexpansion/", extension.Bgg.Url);

        azul = await Read<BoardGameDto>(await client.PostAsJsonAsync($"{Games}/{azul.Id}/bgg",
            new BoardGameBggRequest("https://boardgamegeek.com/boardgame/42/autre-jeu")));
        Assert.Equal((42, 7.1m), (azul.Bgg.Id, azul.Bgg.Rating));
        Assert.Equal(42, bgg.Asked[^1].BggId);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{azul.Id}/bgg",
            new BoardGameBggRequest("https://example.com/boardgame/42"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{azul.Id}/bgg", new BoardGameBggRequest("999"))).StatusCode);
        Assert.Equal(42, (await client.GetFromJsonAsync<BoardGameDto>($"{Games}/{azul.Id}"))!.Bgg.Id);

        // BGG down: the creation succeeds and the game is looked up at the next refresh.
        bgg.Down = true;
        var dixit = await Create(client, "Dixit");
        Assert.Null(dixit.Bgg.CheckedAt);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Games}/{dixit.Id}/bgg", new BoardGameBggRequest())).StatusCode);
        bgg.Down = false;
        using (var scope = app.Services.CreateScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<GameLibrary>().RefreshDueBggAsync(30, TimeSpan.FromDays(30), default) >= 1);
        Assert.NotNull((await client.GetFromJsonAsync<BoardGameDto>($"{Games}/{dixit.Id}"))!.Bgg.CheckedAt);

        // A new name forgets the match and is looked up again.
        var asked = bgg.Asked.Count;
        dixit = await Read<BoardGameDto>(await client.PutAsJsonAsync($"{Games}/{dixit.Id}", new BoardGameRequest("Dixit Odyssey",
            Notes: "Il manque un lapin", Description: "Faire deviner une carte par une phrase")));
        Assert.Equal(new BggQuery("Dixit Odyssey", false, null), bgg.Asked[asked]);
        Assert.Equal(("Faire deviner une carte par une phrase", "Il manque un lapin"), (dixit.Description, dixit.Notes));
    }

    [Fact]
    public async Task Games_ratings_and_boxes_stay_in_their_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var other = factory.CreateClient().AsUser(Guid.NewGuid());
        var azul = await Create(client, "Azul", categories: ["Abstrait"]);
        var me = azul.Ratings[0].MemberProfileId;

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(png);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "boite.png");
        Assert.True((await Read<BoardGameDto>(await client.PutAsync($"{Games}/{azul.Id}/image", form))).HasImage);
        using (var read = await client.GetAsync($"{Games}/{azul.Id}/image"))
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Games}/{azul.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Games}/{azul.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Games}/{azul.Id}", new BoardGameRequest("Piratage"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Games}/{azul.Id}/gone", new BoardGameGoneRequest(null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Games}/{azul.Id}/ratings/{me}",
            new BoardGameRatingRequest(1, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Games}/{azul.Id}")).StatusCode);
        Assert.Empty(await List(other, "state=any"));
        Assert.Empty((await other.GetFromJsonAsync<List<string>>("/api/games/categories"))!);
        // A base game of another household is rejected.
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync(Games,
            new BoardGameCreateRequest("Extension pirate", BaseGameId: azul.Id))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Games}/{azul.Id}/image")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Games}/{azul.Id}/image")).StatusCode);
    }

    [Fact]
    public async Task The_assistant_adds_rates_and_suggests_in_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();

        var tools = (await mcp.ListToolsAsync()).Select(tool => tool.Name).ToList();
        Assert.Contains("suggest_board_game", tools);
        Assert.Contains("rate_board_game", tools);
        Assert.DoesNotContain(tools, t => t.StartsWith("delete_board_game", StringComparison.Ordinal));

        var codenames = await Call(mcp, "create_board_game", new()
        {
            ["name"] = "Codenames", ["minPlayers"] = 2, ["maxPlayers"] = 8, ["minMinutes"] = 15, ["maxMinutes"] = 15, ["minAge"] = 10,
            ["categories"] = new[] { "Ambiance" },
        });
        var id = codenames.GetProperty("id").GetString();
        var profile = codenames.GetProperty("ratings")[0].GetProperty("memberProfileId").GetString();
        var rated = await Call(mcp, "rate_board_game", new() { ["gameId"] = id, ["memberProfileId"] = profile, ["rating"] = 9 });
        Assert.Equal(9m, rated.GetProperty("mean").GetDecimal());
        Assert.Single((await Call(mcp, "search_board_games", new() { ["players"] = 4, ["maxMinutes"] = 30 })).EnumerateArray());

        var gone = await Call(mcp, "set_board_game_state", new() { ["gameId"] = id, ["state"] = "gone", ["reason"] = "Prêté jamais rendu" });
        Assert.Equal("gone", gone.GetProperty("state").GetString());
        Assert.Equal("home", (await Call(mcp, "set_board_game_state", new() { ["gameId"] = id, ["state"] = "home" })).GetProperty("state").GetString());
        Assert.Contains("Plus à la maison", await Error(mcp, "set_board_game_state", new() { ["gameId"] = id, ["state"] = "notwanted" }));

        var suggested = await Call(mcp, "suggest_board_game", new()
        {
            ["name"] = "Cascadia", ["reason"] = "Tu as aimé Azul.", ["minPlayers"] = 1, ["maxPlayers"] = 4,
        });
        Assert.Equal("suggested", suggested.GetProperty("state").GetString());
        Assert.Contains("Accepte", await Error(mcp, "rate_board_game",
            new() { ["gameId"] = suggested.GetProperty("id").GetString(), ["memberProfileId"] = profile, ["rating"] = 5 }));
        var accepted = await Call(mcp, "accept_board_game_suggestion", new() { ["gameId"] = suggested.GetProperty("id").GetString() });
        Assert.Equal(("wanted", "Tu as aimé Azul."), (accepted.GetProperty("state").GetString(), accepted.GetProperty("suggestionReason").GetString()));
        Assert.Contains("gameId", await Error(mcp, "suggest_board_game", new() { ["reason"] = "Sans nom" }));

        Assert.Contains("introuvable", await Error(neighbour, "get_board_game", new() { ["gameId"] = id }));
        Assert.Contains("introuvable", await Error(neighbour, "rate_board_game", new() { ["gameId"] = id, ["memberProfileId"] = profile, ["rating"] = 1 }));
        Assert.Empty((await Call(neighbour, "search_board_games", new() { ["state"] = "any" })).EnumerateArray());
    }

    [Fact]
    public async Task The_read_contract_lists_the_games_at_home_of_one_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var clientA = factory.CreateClient().AsUser(Guid.NewGuid());
        using var clientB = factory.CreateClient().AsUser(Guid.NewGuid());
        var dobble = await Create(clientA, "Dobble", minPlayers: 2, maxPlayers: 8, minAge: 6);
        await Read<BoardGameDto>(await clientA.PutAsJsonAsync($"{Games}/{dobble.Id}/ratings/{dobble.Ratings[0].MemberProfileId}",
            new BoardGameRatingRequest(7, null)));
        await Create(clientA, "Wingspan", "wanted");
        await Create(clientB, "Autre foyer");

        Guid household;
        await using (var db = factory.CreateDbContext())
            household = await db.BoardGames.Where(g => g.Id == dobble.Id).Select(g => g.HouseholdId).SingleAsync();
        using var scope = factory.Services.CreateScope();
        var game = Assert.Single(await scope.ServiceProvider.GetRequiredService<GamesReadContract>().GamesAtHomeAsync(household, default));
        Assert.Equal((dobble.Id, 2, 8, 6, 7m), (game.GameId, game.MinPlayers!.Value, game.MaxPlayers!.Value, game.MinAge!.Value, game.Mean!.Value));
        Assert.Equal(7, Assert.Single(game.Ratings).Rating);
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
