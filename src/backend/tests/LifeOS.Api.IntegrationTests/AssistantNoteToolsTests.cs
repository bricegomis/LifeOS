using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0046: Claude searches, writes and files the notes of its account, and never deletes one for good.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AssistantNoteToolsTests(PostgresContainerFixture postgres)
{
    [Fact]
    public async Task The_assistant_writes_the_notes_of_its_account_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var mcp = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();
        await using var neighbour = await factory.CreateClient().AsUser(Guid.NewGuid()).ConnectMcpAsync();

        var names = (await mcp.ListToolsAsync()).Select(tool => tool.Name).Where(name => name.Contains("note", StringComparison.Ordinal)).ToList();
        foreach (var name in new[] { "search_notes", "get_note", "get_note_tags", "create_note", "update_note", "replace_note_passage",
            "append_to_note", "move_note", "archive_note", "restore_note" }) Assert.Contains(name, names);
        Assert.DoesNotContain(names, name => name.StartsWith("delete", StringComparison.Ordinal) || name.StartsWith("remove", StringComparison.Ordinal));

        var garden = await Call(mcp, "create_note", new() { ["title"] = "Jardin", ["tags"] = new[] { "Maison" } });
        var gardenId = garden.GetProperty("id").GetString();
        var note = await Call(mcp, "create_note", new() { ["content"] = "# Semis\n- [ ] Fèves\n- [ ] Pois\nVoir [[Jardin]]", ["inbox"] = true });
        var id = note.GetProperty("id").GetString();
        Assert.True(note.GetProperty("isInbox").GetBoolean());
        Assert.Contains($"[[{gardenId}|Jardin]]", Content(note));
        Assert.Equal("Fèves", (await Call(mcp, "search_notes", new() { ["query"] = "FEVES" }))[0].GetProperty("excerpt").GetString());
        Assert.Equal(["Maison"], (await Call(mcp, "get_note_tags", new())).EnumerateArray().Select(t => t.GetString()));

        note = await Call(mcp, "replace_note_passage", new() { ["noteId"] = id, ["oldText"] = "- [ ] Fèves", ["newText"] = "- [x] Fèves d'Aguadulce" });
        Assert.StartsWith("# Semis\n- [x] Fèves d'Aguadulce\n- [ ] Pois\n", Content(note));
        Assert.Contains("introuvable", await Error(mcp, "replace_note_passage", new() { ["noteId"] = id, ["oldText"] = "Tomates", ["newText"] = "x" }));
        Assert.Contains("plusieurs fois", await Error(mcp, "replace_note_passage", new() { ["noteId"] = id, ["oldText"] = "- [", ["newText"] = "x" }));

        note = await Call(mcp, "append_to_note", new() { ["noteId"] = id, ["text"] = "Fin." });
        Assert.EndsWith("|Jardin]]\n\nFin.", Content(note));

        var version = note.GetProperty("version").GetInt32();
        Assert.Contains("version", await Error(mcp, "update_note", new() { ["noteId"] = id, ["content"] = "x" }));
        Assert.Contains("entre-temps", await Error(mcp, "update_note", new() { ["noteId"] = id, ["content"] = "x", ["version"] = version - 1 }));
        note = await Call(mcp, "update_note", new() { ["noteId"] = id, ["title"] = "Semis", ["favorite"] = true });
        Assert.EndsWith("Fin.", Content(note));
        note = await Call(mcp, "update_note", new() { ["noteId"] = id, ["content"] = "Court", ["version"] = note.GetProperty("version").GetInt32() });
        Assert.Equal(("Court", "Semis", true), (Content(note), note.GetProperty("title").GetString(), note.GetProperty("isFavorite").GetBoolean()));

        note = await Call(mcp, "move_note", new() { ["noteId"] = id, ["parentId"] = gardenId });
        Assert.Equal((gardenId, false), (note.GetProperty("parentId").GetString(), note.GetProperty("isInbox").GetBoolean()));
        Assert.Contains("elle-même", await Error(mcp, "move_note", new() { ["noteId"] = gardenId, ["parentId"] = id }));
        await Call(mcp, "archive_note", new() { ["noteId"] = gardenId });
        Assert.Empty((await Call(mcp, "search_notes", new())).EnumerateArray());
        await Call(mcp, "restore_note", new() { ["noteId"] = gardenId });
        Assert.Equal(2, (await Call(mcp, "search_notes", new())).GetArrayLength());

        Assert.Empty((await Call(neighbour, "search_notes", new() { ["state"] = "all" })).EnumerateArray());
        foreach (var tool in new[] { "get_note", "move_note", "archive_note", "restore_note", "update_note" })
            Assert.Contains("introuvable", await Error(neighbour, tool, new() { ["noteId"] = id }));
        Assert.Contains("introuvable", await Error(neighbour, "append_to_note", new() { ["noteId"] = id, ["text"] = "x" }));
        Assert.Contains("introuvable", await Error(neighbour, "replace_note_passage", new() { ["noteId"] = id, ["oldText"] = "Court", ["newText"] = "x" }));
    }

    private static string Content(JsonElement note) => note.GetProperty("content").GetString()!;

    private static async Task<JsonElement> Call(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        Assert.False(result.IsError == true, Text(result));
        return JsonDocument.Parse(Text(result)).RootElement.Clone();
    }

    private static async Task<string> Error(McpClient mcp, string tool, Dictionary<string, object?> arguments)
    {
        var result = await mcp.CallToolAsync(tool, arguments);
        Assert.True(result.IsError == true, Text(result));
        return Text(result);
    }

    private static string Text(CallToolResult result) => string.Join("\n", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
}
