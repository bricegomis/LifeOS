using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Tasks;
using LifeOS.Application.Tasks;
using LifeOS.Application.Tasks.Contracts;
using LifeOS.Domain.Tasks;
using LifeOS.Infrastructure.Persistence;
using LifeOS.Infrastructure.Tasks.Cards;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using PdfSharp.Pdf.IO;
using Testcontainers.PostgreSql;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0051: « Prêt à partir » bags, their printed cards and Claude's tools, per household.</summary>
[Collection(PostgresCollection.Name)]
public sealed class BagsTests(PostgresContainerFixture postgres)
{
    private static readonly BagRequest Work = new("Sac de travail", "work", "green",
        [new("Ordinateur"), new("Repas du midi"), new("Chaussures de sport", true)]);

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<BagDto> Create(HttpClient client, BagRequest bag) => await Read<BagDto>(await client.PostAsJsonAsync("/api/tasks/bags", bag));

    [Fact]
    public async Task A_bag_is_packed_reset_edited_duplicated_and_archived()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var bag = await Create(client, Work);
        var url = $"/api/tasks/bags/{bag.Id}";
        var computer = bag.Items[0];

        bag = await Read<BagDto>(await client.PutAsJsonAsync($"{url}/items/{computer.Id}/packed", new BagItemPackedRequest(true)));
        Assert.Equal([true, false, false], bag.Items.Select(i => i.Packed));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{url}/items/{Guid.NewGuid()}/packed", new BagItemPackedRequest(true))).StatusCode);

        // Reordered, renamed, one removed, one added: the tick follows its item.
        await client.PutAsJsonAsync(url, new BagRequest("Sac du bureau", "backpack", "teal",
            [new("Repas", false, bag.Items[1].Id), new("Serviette"), new("Ordinateur", false, computer.Id)]));
        bag = (await client.GetFromJsonAsync<BagDto>(url))!;
        Assert.Equal(("Sac du bureau", "backpack", "teal"), (bag.Name, bag.Icon, bag.Color));
        Assert.Equal([("Repas", false), ("Serviette", false), ("Ordinateur", true)], bag.Items.Select(i => (i.Label, i.Packed)));
        Assert.Equal(computer.Id, bag.Items[2].Id);

        var copy = await Read<BagDto>(await client.PostAsync($"{url}/duplicate", null));
        Assert.Equal("Sac du bureau (copie)", copy.Name);
        Assert.DoesNotContain(copy.Items, i => i.Packed);
        Assert.DoesNotContain((await Read<BagDto>(await client.PostAsync($"{url}/reset", null))).Items, i => i.Packed);

        Assert.True((await Read<BagDto>(await client.PostAsync($"{url}/archive", null))).Archived);
        Assert.Equal(copy.Id, Assert.Single((await client.GetFromJsonAsync<List<BagDto>>("/api/tasks/bags"))!).Id);
        Assert.Equal(bag.Id, Assert.Single((await client.GetFromJsonAsync<List<BagDto>>("/api/tasks/bags?archived=true"))!).Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([bag.Id]))).StatusCode);
        await client.PostAsync($"{url}/restore", null);
        Assert.Equal(2, (await client.GetFromJsonAsync<List<BagDto>>("/api/tasks/bags"))!.Count);
    }

    [Fact]
    public async Task Invalid_bags_are_refused_and_other_households_see_nothing()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var neighbour = factory.CreateClient().AsUser(Guid.NewGuid());
        foreach (var wrong in new[] { Work with { Name = " " }, Work with { Icon = "rocket" }, Work with { Color = "#fff" }, Work with { Items = [new(" ")] } })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tasks/bags", wrong)).StatusCode);

        var bag = await Create(client, Work);
        var url = $"/api/tasks/bags/{bag.Id}";
        Assert.Empty((await neighbour.GetFromJsonAsync<List<BagDto>>("/api/tasks/bags"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await neighbour.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await neighbour.PutAsJsonAsync(url, Work)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await neighbour.PutAsJsonAsync($"{url}/items/{bag.Items[0].Id}/packed", new BagItemPackedRequest(true))).StatusCode);
        foreach (var action in new[] { "duplicate", "archive", "restore", "reset" })
            Assert.Equal(HttpStatusCode.NotFound, (await neighbour.PostAsync($"{url}/{action}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await neighbour.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([bag.Id]))).StatusCode);
    }

    [Fact]
    public async Task The_cards_are_an_a4_pdf_of_the_lists_as_they_are_and_a_later_change_asks_for_a_new_one()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var bag = await Create(client, Work);
        var suitcase = await Create(client, new("Valise", "luggage", "purple", [.. Enumerable.Range(1, 40).Select(i => new BagItemRequest($"Élément {i}"))]));
        Assert.Equal(("never", 1, 3), (bag.CardState, bag.Cards, suitcase.Cards));

        // One card, three for the suitcase, eight blank: two sheets of ten, both sides.
        var response = await client.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([bag.Id, suitcase.Id], 8));
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        using (var pdf = PdfReader.Open(new MemoryStream(await response.Content.ReadAsByteArrayAsync()), PdfDocumentOpenMode.Import))
        {
            Assert.Equal(4, pdf.PageCount);
            Assert.Equal(210, pdf.Pages[0].Width.Millimeter, 1);
            Assert.Equal(297, pdf.Pages[0].Height.Millimeter, 1);
        }

        bag = (await client.GetFromJsonAsync<BagDto>($"/api/tasks/bags/{bag.Id}"))!;
        Assert.Equal("current", bag.CardState);
        Assert.NotNull(bag.PrintedAt);
        bag = await Read<BagDto>(await client.PutAsJsonAsync($"/api/tasks/bags/{bag.Id}", Work with { Items = [new("Ordinateur")] }));
        Assert.Equal("stale", bag.CardState);
        bag = await Read<BagDto>(await client.PutAsJsonAsync($"/api/tasks/bags/{bag.Id}", Work));
        Assert.Equal("current", bag.CardState);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([], 1000))).StatusCode);
        Assert.True((await client.PostAsJsonAsync("/api/tasks/bag-cards", new BagCardsRequest([], 4))).IsSuccessStatusCode);
    }

    [Fact]
    public void Every_colour_and_icon_can_be_printed_and_any_text_too()
    {
        Assert.Equal(Bag.Colors.Keys.Order(), BagCardsPdf.ColorCodes.Order());
        Assert.Equal(Bag.Icons.Keys.Order(), BagCardsPdf.IconCodes.Order());
        foreach (var (icon, color) in Bag.Icons.Keys.Zip(Bag.Colors.Keys))
            Assert.NotEmpty(BagCardsPdf.Render([new BagCardContent(new string('W', 40), icon, color, [new string('M', 200), "Crème 🧴 solaire", "🎒", "Čapka"], ["«Œuvre» à 5 €"])], 1));
    }

    [Fact]
    public async Task Claude_reads_and_changes_the_bags_of_its_household()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        var bag = await Call(mcp, "create_bag", new()
        {
            ["name"] = "Sac de rando", ["icon"] = "hiking", ["color"] = "teal", ["items"] = new[] { "Gourde", "Pique-nique" }, ["options"] = new[] { "Bâtons" },
        });
        var id = bag.GetProperty("id").GetString();
        Assert.Equal(["Gourde", "Pique-nique", "Bâtons"], Labels(bag));

        bag = await Call(mcp, "add_bag_item", new() { ["bagId"] = id, ["label"] = "Carte", ["position"] = 1 });
        Assert.Equal(["Carte", "Gourde", "Pique-nique", "Bâtons"], Labels(bag));
        var item = bag.GetProperty("items")[2].GetProperty("id").GetString();
        bag = await Call(mcp, "update_bag_item", new() { ["bagId"] = id, ["itemId"] = item, ["label"] = "Sandwichs", ["optional"] = true, ["packed"] = true });
        Assert.Equal(["Carte", "Gourde", "Bâtons", "Sandwichs"], Labels(bag));
        Assert.True(bag.GetProperty("items")[3].GetProperty("packed").GetBoolean());
        bag = await Call(mcp, "reset_bag", new() { ["bagId"] = id });
        Assert.DoesNotContain(bag.GetProperty("items").EnumerateArray(), i => i.GetProperty("packed").GetBoolean());
        bag = await Call(mcp, "remove_bag_item", new() { ["bagId"] = id, ["itemId"] = item });
        Assert.Equal(["Carte", "Gourde", "Bâtons"], Labels(bag));
        bag = await Call(mcp, "update_bag", new() { ["bagId"] = id, ["color"] = "red" });
        Assert.Equal(("Sac de rando", "red"), (bag.GetProperty("name").GetString(), bag.GetProperty("color").GetString()));
        var copy = await Call(mcp, "duplicate_bag", new() { ["bagId"] = id });
        await Call(mcp, "archive_bag", new() { ["bagId"] = id });
        Assert.Equal(copy.GetProperty("id").GetString(), Assert.Single((await Call(mcp, "list_bags", new())).EnumerateArray()).GetProperty("id").GetString());
        Assert.Equal("Sac de rando", (await Call(mcp, "get_bag", new() { ["bagId"] = id })).GetProperty("name").GetString());

        Assert.Empty((await Call(neighbour, "list_bags", new())).EnumerateArray());
        var refused = await neighbour.CallToolAsync("add_bag_item", Json(new() { ["bagId"] = id, ["label"] = "Intrus" }));
        Assert.True(refused.IsError);
        Assert.Contains("introuvable", Text(refused));
    }

    [Fact]
    public async Task The_migration_gives_the_first_three_bags_to_the_households_that_exist()
    {
        await using var container = new PostgreSqlBuilder("postgres:16-alpine").WithDatabase("bags").WithUsername("bags").WithPassword("bags").Build();
        await container.StartAsync();
        var options = new DbContextOptionsBuilder<LifeOSDbContext>().UseNpgsql(container.GetConnectionString()).Options;
        await using var db = new LifeOSDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20261231091910_PrivateTasks");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO households.households ("Id", "Name", "CreatedAt", "UpdatedAt")
            VALUES ('00000000-0000-0000-0000-000000000001', 'Foyer', now(), now());
            """);
        await db.GetService<IMigrator>().MigrateAsync();

        var bags = (await db.Bags.ToListAsync()).OrderBy(b => b.Name, StringComparer.Ordinal).ToList();
        Assert.Equal([("Sac de piscine", "blue", 8, 0), ("Sac de sport", "orange", 6, 0), ("Sac de travail", "green", 6, 2)],
            bags.Select(b => (b.Name, b.Color, b.Items.Count(i => !i.IsOptional), b.Items.Count(i => i.IsOptional))));
        Assert.Equal(["Maillot de bain", "Bonnet", "Lunettes", "Serviette", "Gel douche", "Jeton de casier", "Affaires propres (rechange)", "Sac pour le linge sale"],
            bags[0].OrderedItems.Select(i => i.Label));
        Assert.All(bags, b => Assert.True(Bag.Icons.ContainsKey(b.Icon) && b.CardState == "never" && b.Items.All(i => !i.IsPacked)));
    }

    private static IEnumerable<string?> Labels(JsonElement bag) => bag.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("label").GetString());

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, Json(arguments));
        Assert.True(result.IsError != true, $"{tool} failed: {Text(result)}");
        return JsonDocument.Parse(Text(result)).RootElement.Clone();
    }

    private static Dictionary<string, object?> Json(Dictionary<string, object?> arguments) =>
        arguments.ToDictionary(pair => pair.Key, pair => (object?)JsonSerializer.SerializeToElement(pair.Value));

    private static string Text(CallToolResult result) => string.Join("", result.Content.OfType<TextContentBlock>().Select(block => block.Text));
}
