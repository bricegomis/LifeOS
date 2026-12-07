using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Needs;
using LifeOS.Application.Food.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0030: the food needs page per profile, the reintroduction journal tied to library foods, the kitchen and the tools.</summary>
[Collection(PostgresCollection.Name)]
public sealed class FoodNeedsTests(PostgresContainerFixture postgres)
{
    private const string Needs = "/api/food/needs";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<Guid> Food(HttpClient client, string name) =>
        (await Read<FoodItemDto>(await client.PostAsJsonAsync("/api/food/foods", new FoodRequest(name, "100 g", null, Family: "legume")))).Id;

    private static Task<FoodNeedsDto> Page(HttpClient client) => client.GetFromJsonAsync<FoodNeedsDto>(Needs)!;

    [Fact]
    public async Task Needs_follow_their_level_and_a_reintroduction_keeps_its_journal_tied_to_library_foods()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var profile = Assert.Single((await Page(client)).Profiles).ProfileId;

        var gluten = await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules", new NeedRuleCreateRequest(profile, "Gluten", "avoid")));
        await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profile, "Caséine A1", "limit", "Préférer chèvre et brebis")));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profile, "Légumineuses", "reintroduce"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profile, "FODMAP", "favor"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profile, "Gluten", "limit"))).StatusCode);
        var legumes = await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profile, "Légumineuses", "reintroduce", null, "Lentilles corail, 40 g crues")));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Needs}/rules/{gluten.Id}/trials",
            new NeedTrialRequest(null, null, "pain", null, "good"))).StatusCode);

        // Trials tied to a library food; an archived food can no longer be picked but keeps its trials.
        var lentils = await Food(client, "Lentilles corail");
        var chickpeas = await Food(client, "Pois chiches");
        var day = new DateOnly(2026, 11, 30);
        legumes = await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules/{legumes.Id}/trials",
            new NeedTrialRequest(day, lentils, "dhal", "40 g crues", "good")));
        legumes = await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules/{legumes.Id}/trials",
            new NeedTrialRequest(day.AddDays(1), chickpeas, null, "1 c. à soupe", "mild", "ballonnements")));
        Assert.Equal((2, 1, 1, 0), (legumes.TrialsOfStep, legumes.GoodOfStep, legumes.MildOfStep, legumes.BadOfStep));
        Assert.Equal("Pois chiches", legumes.Journal[0].FoodName);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Needs}/rules/{legumes.Id}/trials",
            new NeedTrialRequest(day, null, null, null, "good"))).StatusCode);

        var lentilTrials = await client.GetFromJsonAsync<List<FoodTrialDto>>($"{Needs}/foods/{lentils}/trials");
        Assert.Equal(("Légumineuses", "dhal", "good"), (Assert.Single(lentilTrials!).RuleSubject, lentilTrials![0].What, lentilTrials[0].Verdict));

        (await client.DeleteAsync($"/api/food/foods/{chickpeas}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"{Needs}/rules/{legumes.Id}/trials",
            new NeedTrialRequest(day, chickpeas, null, null, "good"))).StatusCode);
        var archivedTrial = legumes.Journal[0];
        Assert.True((await Read<NeedRuleDto>(await client.PutAsJsonAsync($"{Needs}/rules/{legumes.Id}/trials/{archivedTrial.Id}",
            new NeedTrialRequest(archivedTrial.Date, chickpeas, null, "2 c. à soupe", "mild")))).Journal[0].FoodArchived);
        Assert.Single((await client.GetFromJsonAsync<List<FoodTrialDto>>($"{Needs}/foods/{chickpeas}/trials"))!);

        // A new step starts a new count; the old one stays in the journal.
        legumes = await Read<NeedRuleDto>(await client.PostAsJsonAsync($"{Needs}/rules/{legumes.Id}/step",
            new NeedStepRequest("Lentilles corail, 60 g crues")));
        Assert.Equal(("Lentilles corail, 60 g crues", 0), (legumes.Step, legumes.TrialsOfStep));
        var change = legumes.Journal.Single(e => e.Kind == "step");
        Assert.Equal(("Lentilles corail, 40 g crues", "Lentilles corail, 60 g crues"), (change.FromStep, change.ToStep));
        legumes = await Read<NeedRuleDto>(await client.DeleteAsync($"{Needs}/rules/{legumes.Id}/entries/{change.Id}"));
        Assert.Equal(2, legumes.Journal.Count);

        // A reintroduction done becomes a limit: no step shown, journal kept.
        legumes = await Read<NeedRuleDto>(await client.PutAsJsonAsync($"{Needs}/rules/{legumes.Id}",
            new NeedRuleRequest("Légumineuses", "limit", "Lentilles corail OK")));
        Assert.Equal(("limit", (string?)null, 2), (legumes.Level, legumes.Step, legumes.Journal.Count));

        // Notes, habits and equipment.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Needs}/profiles/{profile}/notes",
            new NeedsTextRequest("N'aime pas la coriandre"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Needs}/habits", new NeedsTextRequest("Batch le dimanche"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"{Needs}/profiles/{Guid.NewGuid()}/notes",
            new NeedsTextRequest("x"))).StatusCode);
        var oven = await Read<KitchenEquipmentDto>(await client.PostAsJsonAsync($"{Needs}/equipment",
            new KitchenEquipmentRequest("Four à gaz", true, "Chauffe par le bas")));
        await Read<KitchenEquipmentDto>(await client.PostAsJsonAsync($"{Needs}/equipment", new KitchenEquipmentRequest("Micro-ondes", false)));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{Needs}/equipment",
            new KitchenEquipmentRequest("Four à gaz", false))).StatusCode);

        var page = await Page(client);
        var mine = Assert.Single(page.Profiles);
        Assert.Equal(["Gluten", "Caséine A1", "Légumineuses"], mine.Rules.Select(r => r.Subject));
        Assert.Equal(("N'aime pas la coriandre", "Batch le dimanche"), (mine.Notes, page.Habits));
        Assert.Equal(["Four à gaz", "Micro-ondes"], page.Equipment.Select(e => e.Name));

        // The planner's contract reads the same needs.
        Guid household;
        await using (var db = factory.CreateDbContext())
            household = await db.NeedRules.Where(r => r.Id == gluten.Id).Select(r => r.HouseholdId).SingleAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var needs = await scope.ServiceProvider.GetRequiredService<FoodReadContract>().NeedsAsync(household, default);
            Assert.Equal(3, needs.Rules.Count);
            Assert.Equal("Batch le dimanche", needs.Habits);
        }

        // Empty text clears; deleting removes.
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"{Needs}/habits", new NeedsTextRequest(" "))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Needs}/equipment/{oven.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Needs}/rules/{legumes.Id}")).StatusCode);
        page = await Page(client);
        Assert.Equal((null, 1, 2), (page.Habits, page.Equipment.Count, page.Profiles[0].Rules.Count));
        Assert.Empty((await client.GetFromJsonAsync<List<FoodTrialDto>>($"{Needs}/foods/{lentils}/trials"))!);
    }

    [Fact]
    public async Task A_household_never_sees_nor_changes_another_households_needs()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var a = factory.CreateClient().AsUser(Guid.NewGuid());
        using var b = factory.CreateClient().AsUser(Guid.NewGuid());
        var profileA = Assert.Single((await Page(a)).Profiles).ProfileId;
        var rule = await Read<NeedRuleDto>(await a.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(profileA, "FODMAP", "reintroduce", null, "Ail infusé")));
        var equipment = await Read<KitchenEquipmentDto>(await a.PostAsJsonAsync($"{Needs}/equipment", new KitchenEquipmentRequest("Congélateur", true)));
        var foodA = await Food(a, "Ail");
        var foodB = await Food(b, "Oignon");

        var pageB = await Page(b);
        Assert.Empty(pageB.Equipment);
        Assert.Empty(Assert.Single(pageB.Profiles).Rules);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Needs}/rules/{rule.Id}", new NeedRuleRequest("x", "avoid"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{Needs}/rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync($"{Needs}/rules/{rule.Id}/trials",
            new NeedTrialRequest(null, foodB, null, null, "good"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Needs}/equipment/{equipment.Id}",
            new KitchenEquipmentRequest("x", false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Needs}/profiles/{profileA}/notes", new NeedsTextRequest("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"{Needs}/foods/{foodA}/trials")).StatusCode);
        // B's profile and B's food are refused in A's household.
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync($"{Needs}/rules",
            new NeedRuleCreateRequest(pageB.Profiles[0].ProfileId, "Gluten", "avoid"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync($"{Needs}/rules/{rule.Id}/trials",
            new NeedTrialRequest(null, foodB, null, null, "good"))).StatusCode);
    }

    [Fact]
    public async Task The_assistant_reads_and_fills_the_needs_of_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var http = factory.CreateClient().AsUser(Guid.NewGuid());
        await using var mcp = await http.ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        var profile = Assert.Single((await Page(http)).Profiles).ProfileId;
        var lentils = await Food(http, "Lentilles corail");

        var legumes = await Call(mcp, "save_food_need", new()
        {
            ["profileId"] = profile, ["subject"] = "Légumineuses", ["level"] = "reintroduce", ["step"] = "40 g crues",
        });
        var id = legumes.GetProperty("id").GetString();
        Assert.Contains("profil", await Error(mcp, "save_food_need", new() { ["subject"] = "Gluten", ["level"] = "avoid" }));
        var logged = await Call(mcp, "log_reintroduction_trial", new() { ["needId"] = id, ["foodId"] = lentils, ["verdict"] = "good" });
        Assert.Equal("Lentilles corail", logged.GetProperty("journal")[0].GetProperty("foodName").GetString());
        var stepped = await Call(mcp, "change_reintroduction_step", new() { ["needId"] = id, ["step"] = "60 g crues" });
        Assert.Equal("60 g crues", stepped.GetProperty("step").GetString());
        await Call(mcp, "save_kitchen_equipment", new() { ["name"] = "Micro-ondes", ["has"] = false });
        Assert.Contains("enregistrées", Text(await mcp.CallToolAsync("set_kitchen_habits", Json(new() { ["text"] = "30 min en semaine" }))));
        Assert.Contains("enregistrées", Text(await mcp.CallToolAsync("set_food_needs_notes",
            Json(new() { ["profileId"] = profile, ["text"] = "Aime les épices" }))));

        var page = await Call(mcp, "get_food_needs", new());
        Assert.Equal("30 min en semaine", page.GetProperty("habits").GetString());
        Assert.False(page.GetProperty("equipment")[0].GetProperty("has").GetBoolean());
        Assert.Equal("Aime les épices", page.GetProperty("profiles")[0].GetProperty("notes").GetString());
        var food = await Call(mcp, "get_food", new() { ["foodId"] = lentils });
        Assert.Equal("Légumineuses", food.GetProperty("trials")[0].GetProperty("ruleSubject").GetString());

        Assert.Contains("introuvable", await Error(neighbour, "log_reintroduction_trial", new() { ["needId"] = id, ["what"] = "x", ["verdict"] = "good" }));
        Assert.Contains("introuvable", await Error(neighbour, "delete_food_need", new() { ["needId"] = id }));
        Assert.Empty((await Call(neighbour, "get_food_needs", new())).GetProperty("profiles")[0].GetProperty("rules").EnumerateArray());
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
