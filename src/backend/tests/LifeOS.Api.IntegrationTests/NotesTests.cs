using System.Net;
using System.Net.Http.Json;
using LifeOS.Api.Notes;
using LifeOS.Api.Tasks;
using LifeOS.Application.Notes;
using LifeOS.Application.Tasks.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.Api.IntegrationTests;

/// <summary>ADR 0046: notes private to their account, in a tree, linked by id, never overwritten.</summary>
[Collection(PostgresCollection.Name)]
public sealed class NotesTests(PostgresContainerFixture postgres)
{
    private const string Pages = "/api/notes/pages";

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<NoteDto> Create(HttpClient client, string? title, string? content = null, Guid? parent = null, bool inbox = false,
        params string[] tags) =>
        await Read<NoteDto>(await client.PostAsJsonAsync(Pages, new NoteCreateRequest(title, content, null, tags, parent, null, inbox)));

    private static Task<HttpResponseMessage> Write(HttpClient client, NoteDto note, string title, string content, int? version = null) =>
        client.PutAsJsonAsync($"{Pages}/{note.Id}", new NoteWriteRequest(title, content, note.Icon, note.Tags, version ?? note.Version));

    private static async Task<NoteDto> Get(HttpClient client, Guid id) => (await client.GetFromJsonAsync<NoteDto>($"{Pages}/{id}"))!;

    private static async Task<List<NoteSummaryDto>> List(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<NoteSummaryDto>>(Pages + query))!;

    private static Task<HttpResponseMessage> Move(HttpClient client, Guid id, Guid? parent) =>
        client.PostAsJsonAsync($"{Pages}/{id}/move", new NoteMoveRequest(parent));

    [Fact]
    public async Task A_note_is_seen_by_its_author_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());
        var note = await Create(client, "Jardin", "secret", null, false, "idée");
        var other = await Create(stranger, "À moi", $"Voir [[{note.Id}|Jardin]]");

        Assert.Equal([other.Id], (await List(stranger)).Select(n => n.Id));
        Assert.Empty(await List(stranger, "?query=secret"));
        Assert.Empty((await stranger.GetFromJsonAsync<List<string>>("/api/notes/tags"))!);
        // The link to someone else's page is only a title to create.
        Assert.Equal("Voir [[Jardin]]", other.Content);
        Assert.Empty((await Get(client, note.Id)).Backlinks);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Pages}/{note.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write(stranger, note, "x", "x")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Move(stranger, note.Id, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"{Pages}/{note.Id}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"{Pages}/{note.Id}/restore", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"{Pages}/{note.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"{Pages}/{note.Id}/favorite", new NoteFavoriteRequest(true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"{Pages}/{note.Id}/project", new NoteProjectRequest(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move(stranger, other.Id, note.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await stranger.PostAsJsonAsync(Pages, new NoteCreateRequest("x", ParentId: note.Id))).StatusCode);
    }

    [Fact]
    public async Task A_change_made_elsewhere_is_never_overwritten()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var note = await Create(client, "Jardin", "Semer");
        var computer = await Read<NoteDto>(await Write(client, note, "Jardin", "Semer et arroser"));
        Assert.Equal(note.Version + 1, computer.Version);

        var phone = await Write(client, note, "Jardin", "Autre chose");
        Assert.Equal(HttpStatusCode.Conflict, phone.StatusCode);
        Assert.Contains("modifié ailleurs", await phone.Content.ReadAsStringAsync());
        Assert.Equal("Semer et arroser", (await Get(client, note.Id)).Content);

        // A favourite, a move or an archive is not a change of text: the version being written stays good.
        await client.PutAsJsonAsync($"{Pages}/{note.Id}/favorite", new NoteFavoriteRequest(true));
        var saved = await Read<NoteDto>(await Write(client, computer, "Jardin", "Semer, arroser"));
        Assert.True(saved.IsFavorite);
        Assert.Single(await List(client, "?state=favorites"));
    }

    [Fact]
    public async Task The_same_note_sent_twice_by_a_device_is_created_once()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var request = new NoteCreateRequest(null, "Idée du train", Inbox: true, Id: Guid.NewGuid());
        var first = await Read<NoteDto>(await client.PostAsJsonAsync(Pages, request));
        var second = await Read<NoteDto>(await client.PostAsJsonAsync(Pages, request));
        Assert.Equal((request.Id!.Value, first.Id, "Idée du train", true), (first.Id, second.Id, first.Name, first.IsInbox));
        Assert.Single(await List(client, "?state=inbox"));

        await Read<NoteDto>(await Move(client, first.Id, null));
        Assert.Empty(await List(client, "?state=inbox"));
        Assert.Single(await List(client));
    }

    [Fact]
    public async Task Moving_a_page_keeps_its_subpages_and_refuses_a_loop()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var home = await Create(client, "Maison");
        var garden = await Create(client, "Jardin");
        var kitchen = await Create(client, "Potager", null, garden.Id, inbox: true);
        Assert.False(kitchen.IsInbox);
        var beans = await Create(client, "Fèves", null, kitchen.Id);
        Assert.Equal(["Jardin", "Potager"], beans.Ancestors.Select(a => a.Name));

        Assert.Equal(HttpStatusCode.BadRequest, (await Move(client, garden.Id, beans.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move(client, garden.Id, garden.Id)).StatusCode);
        await Read<NoteDto>(await Move(client, garden.Id, home.Id));
        Assert.Equal(["Maison", "Jardin", "Potager"], (await Get(client, beans.Id)).Ancestors.Select(a => a.Name));
        Assert.Equal(["Potager"], (await Get(client, garden.Id)).Children.Select(c => c.Name));
    }

    [Fact]
    public async Task Links_follow_their_page_through_a_new_title_and_create_missing_pages()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var garden = await Create(client, "Jardin");
        var plan = await Create(client, "Plan", "D'abord\n- voir [[jardin]] et [[Potager]]\n`[[Jardin]]`");
        Assert.Equal($"D'abord\n- voir [[{garden.Id}|Jardin]] et [[Potager]]\n`[[Jardin]]`", plan.Content);
        Assert.Equal([garden.Id], plan.Links.Select(l => l.Id));
        var backlink = Assert.Single((await Get(client, garden.Id)).Backlinks);
        Assert.Equal((plan.Id, "Plan", "voir Jardin et Potager"), (backlink.Id, backlink.Name, backlink.Excerpt));

        // The database keeps microseconds: compare dates read from it.
        plan = await Get(client, plan.Id);
        await Read<NoteDto>(await Write(client, garden, "Grand jardin", ""));
        var after = await Get(client, plan.Id);
        Assert.Contains($"[[{garden.Id}|Grand jardin]]", after.Content);
        Assert.Equal((plan.Version, plan.UpdatedAt), (after.Version, after.UpdatedAt));
        Assert.Contains(plan.Id, (await List(client, "?query=grand%20jardin")).Select(n => n.Id));

        // Creating the missing page links it, without a new version of the page that cites it.
        var kitchen = await Create(client, "Potager");
        after = await Get(client, plan.Id);
        Assert.Contains($"[[{kitchen.Id}|Potager]]", after.Content);
        Assert.Equal(plan.Version, after.Version);

        // Two pages with the same title: nothing is guessed.
        var (one, two) = (await Create(client, "Double"), await Create(client, "Double"));
        Assert.NotEqual(one.Id, two.Id);
        Assert.Equal("[[Double]]", (await Create(client, "Doute", "[[Double]]")).Content);
    }

    [Fact]
    public async Task Archives_come_back_together_and_only_they_are_deleted_for_good()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var root = await Create(client, "Maison");
        var old = await Create(client, "Ancien", null, root.Id);
        var garden = await Create(client, "Jardin", null, root.Id);
        var beans = await Create(client, "Fèves", null, garden.Id);
        var plan = await Create(client, "Plan", "[[Fèves]]");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"{Pages}/{garden.Id}")).StatusCode);

        await client.PostAsync($"{Pages}/{old.Id}/archive", null);
        await Read<NoteDto>(await client.PostAsync($"{Pages}/{root.Id}/archive", null));
        Assert.Equal([plan.Id], (await List(client)).Select(n => n.Id));
        Assert.Equal(4, (await List(client, "?state=archived")).Count);
        Assert.True((await Get(client, plan.Id)).Links.Single().IsArchived);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move(client, plan.Id, garden.Id)).StatusCode);

        // A subpage alone comes back at the first level with its own subpages; the one archived earlier stays.
        var restored = await Read<NoteDto>(await client.PostAsync($"{Pages}/{garden.Id}/restore", null));
        Assert.Null(restored.ParentId);
        Assert.Equal(["Fèves"], restored.Children.Select(c => c.Name));
        await Read<NoteDto>(await client.PostAsync($"{Pages}/{root.Id}/restore", null));
        Assert.Equal([old.Id], (await List(client, "?state=archived")).Select(n => n.Id));

        await client.PostAsync($"{Pages}/{garden.Id}/archive", null);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Pages}/{garden.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Pages}/{beans.Id}")).StatusCode);
        Assert.Equal("[[Fèves]]", (await Get(client, plan.Id)).Content);
        Assert.Equal(4 - 1, (await List(client, "?state=all")).Count);
    }

    [Fact]
    public async Task Search_ignores_accents_and_case_and_puts_titles_first()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        var title = await Create(client, "Fèves", "À semer");
        var text = await Create(client, "Potager", "Bonjour\n- [ ] planter les FÈVES d'été", null, false, "Légumes");
        await Create(client, "100 %", "rien");

        Assert.Equal([title.Id, text.Id], (await List(client, "?query=feves")).Select(n => n.Id));
        Assert.Equal("planter les FÈVES d'été", (await List(client, "?query=ete%20feves")).Single().Excerpt);
        Assert.Equal([text.Id], (await List(client, "?query=legumes")).Select(n => n.Id));
        Assert.Equal([text.Id], (await List(client, "?tag=l%C3%A9gumes")).Select(n => n.Id));
        Assert.Empty(await List(client, "?query=%25"));
        Assert.Empty(await List(client, "?query=feves%20absent"));
        Assert.Equal(["Légumes"], (await client.GetFromJsonAsync<List<string>>("/api/notes/tags"))!);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Pages}?state=autre")).StatusCode);
    }

    [Fact]
    public async Task A_note_is_attached_to_a_project_of_its_household_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());
        var project = (await Read<TaskProjectDetailDto>(await client.PostAsJsonAsync("/api/tasks/projects", new TaskProjectRequest("Cabane", null, null)))).Project;
        var foreign = await Create(stranger, "À moi");
        var refused = await stranger.PutAsJsonAsync($"{Pages}/{foreign.Id}/project", new NoteProjectRequest(project.Id));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Projet introuvable", await refused.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await stranger.PostAsJsonAsync(Pages, new NoteCreateRequest("x", ProjectId: project.Id))).StatusCode);

        var note = await Read<NoteDto>(await client.PostAsJsonAsync(Pages, new NoteCreateRequest("Plans", ProjectId: project.Id)));
        Assert.Equal([note.Id], (await List(client, $"?projectId={project.Id}")).Select(n => n.Id));
        await Read<NoteDto>(await client.PutAsJsonAsync($"{Pages}/{note.Id}/project", new NoteProjectRequest(null)));
        Assert.Empty(await List(client, $"?projectId={project.Id}"));
    }

    private sealed class FakeTitles : ILinkTitleSource
    {
        public Task<string?> ReadAsync(Uri link, CancellationToken ct) =>
            Task.FromResult(link.Host == "titre.example" ? "Tailler un pommier" : null);
    }

    [Fact]
    public async Task A_lone_link_is_saved_first_then_gets_its_page_title()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILinkTitleSource, FakeTitles>()));
        using var client = app.CreateClient().AsUser(Guid.NewGuid());
        var known = await Create(client, null, "https://titre.example/pommier", null, true);
        var unknown = await Create(client, null, "https://muet.example/", null, true);
        Assert.Equal((true, "https://titre.example/pommier", ""), (known.WantsLinkTitle, known.Name, known.Title));

        await LinkTitleWorker.RunOnceAsync(app.Services.GetRequiredService<IServiceScopeFactory>(), CancellationToken.None);
        known = await Get(client, known.Id);
        Assert.Equal(("Tailler un pommier", false, true), (known.Title, known.WantsLinkTitle, known.IsInbox));
        unknown = await Get(client, unknown.Id);
        Assert.Equal(("https://muet.example/", false), (unknown.Name, unknown.WantsLinkTitle));
    }

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private static Task<HttpResponseMessage> Attach(HttpClient client, Guid page, byte[] bytes, string type, string name)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return client.PostAsync($"{Pages}/{page}/files", new MultipartFormDataContent { { file, "file", name } });
    }

    [Fact]
    public async Task Files_are_checked_kept_with_their_page_and_served_to_their_author_only()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient().AsUser(Guid.NewGuid());
        using var stranger = factory.CreateClient().AsUser(Guid.NewGuid());
        var note = await Create(client, "Chalet");
        var photo = await Read<NoteFileDto>(await Attach(client, note.Id, Png, "image/png", "Schéma pompe.png"));
        var quote = await Read<NoteFileDto>(await Attach(client, note.Id, "%PDF-1.7 devis"u8.ToArray(), "application/pdf", "Devis.pdf"));
        Assert.Equal(("Schéma pompe.png", "image/png", 12L, $"files/{photo.Id}"), (photo.Name, photo.ContentType, photo.Size, photo.Path));

        // The content decides, not the announced type; other types and strangers are refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await Attach(client, note.Id, "<svg onload=x>"u8.ToArray(), "image/png", "a.png")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Attach(client, note.Id, "<html>"u8.ToArray(), "application/pdf", "a.pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Attach(client, note.Id, "<svg/>"u8.ToArray(), "image/svg+xml", "a.svg")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Attach(stranger, note.Id, Png, "image/png", "a.png")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/notes/files/{photo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/notes/files/{photo.Id}")).StatusCode);

        var served = await client.GetAsync($"/api/notes/files/{quote.Id}");
        Assert.Equal("application/pdf", served.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF-1.7 devis", await served.Content.ReadAsStringAsync());
        Assert.Equal([photo.Id, quote.Id], (await Get(client, note.Id)).Files.Select(f => f.Id));

        // Neither the ids nor the folder of the files are found by a search; their name in the text is.
        await Read<NoteDto>(await Write(client, note, "Chalet", $"![Schéma pompe]({photo.Path})"));
        Assert.Empty(await List(client, "?query=files"));
        Assert.Equal("Schéma pompe", Assert.Single(await List(client, "?query=schema")).Excerpt);

        // The page goes with its files, except the one another page shows.
        var other = await Create(client, "Pompe", $"![Schéma]({photo.Path})");
        await client.PostAsync($"{Pages}/{note.Id}/archive", null);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Pages}/{note.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/notes/files/{photo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/notes/files/{quote.Id}")).StatusCode);
        Assert.Equal(photo.Id, Assert.Single((await Get(client, other.Id)).Files).Id);
        var folder = factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<LifeOS.Infrastructure.Notes.NoteFileStorageOptions>>().Value.StoragePath;
        Assert.Single(Directory.GetFiles(folder));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/notes/files/{photo.Id}")).StatusCode);
        Assert.Empty(Directory.GetFiles(folder));
        Assert.Empty((await Get(client, other.Id)).Files);
    }
}
