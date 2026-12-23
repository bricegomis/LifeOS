using LifeOS.Domain.Notes;

namespace LifeOS.Domain.Tests.Notes;

/// <summary>ADR 0046: a note, its version, its place in the tree and its link title.</summary>
public sealed class NotePageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    private static NotePage Page(string? title = "Jardin", string? content = null, bool inbox = false) =>
        NotePage.Create(null, Guid.NewGuid(), Guid.NewGuid(), title, content, null, null, inbox, Now);

    [Fact]
    public void The_version_moves_only_when_the_text_changes()
    {
        var page = Page(content: "Semer");
        Assert.Equal(1, page.Version);
        Assert.False(page.Write("Jardin", "Semer", null, null, Later));
        Assert.Equal((1, Now), (page.Version, page.UpdatedAt));
        Assert.True(page.Write("Jardin", "Semer\r\nArroser", null, null, Later));
        Assert.Equal((2, Later, "Semer\nArroser"), (page.Version, page.UpdatedAt, page.Content));
        page.SetFavorite(true);
        page.Relink("autre");
        Assert.Equal((2, Later), (page.Version, page.UpdatedAt));
    }

    [Fact]
    public void Tags_are_clean_and_everything_is_searchable_without_accents()
    {
        var page = Page("Été", "Récolte des **Fèves**");
        page.Write(page.Title, page.Content, "🌱", [" #Potager ", "potager", "", "Idée"], Later);
        Assert.Equal(["Potager", "Idée"], page.Tags);
        Assert.Contains("ete", page.Search);
        Assert.Contains("feves", page.Search);
        Assert.Contains("idee", page.Search);
        Assert.Throws<ArgumentException>(() => NotePage.CleanTags(Enumerable.Range(0, 21).Select(i => $"t{i}")));
        Assert.Throws<ArgumentException>(() => page.Write(new string('a', 201), "", null, null, Later));
        Assert.Throws<ArgumentException>(() => page.Write("a", new string('a', NotePage.MaxContentLength + 1), null, null, Later));
    }

    [Fact]
    public void A_page_never_goes_under_itself_nor_a_subpage()
    {
        var (root, child, leaf) = (Page(), Page(), Page());
        child.MoveUnder(root.Id, _ => null);
        leaf.MoveUnder(child.Id, _ => null);
        var parents = new Dictionary<Guid, Guid?> { [root.Id] = null, [child.Id] = root.Id, [leaf.Id] = child.Id };
        Assert.Throws<ArgumentException>(() => root.MoveUnder(root.Id, parents.GetValueOrDefault));
        Assert.Throws<ArgumentException>(() => root.MoveUnder(leaf.Id, parents.GetValueOrDefault));
        leaf.MoveUnder(root.Id, parents.GetValueOrDefault);
        Assert.Equal(root.Id, leaf.ParentId);
    }

    [Fact]
    public void Putting_a_page_somewhere_even_at_the_first_level_leaves_the_inbox()
    {
        var page = Page(inbox: true);
        Assert.True(page.IsInbox);
        page.MoveUnder(null, _ => null);
        Assert.False(page.IsInbox);
    }

    [Theory]
    [InlineData(null, "https://example.com/a?b=c", true)]
    [InlineData(null, "  https://example.com  ", true)]
    [InlineData("Titre", "https://example.com", false)]
    [InlineData(null, "Voir https://example.com", false)]
    [InlineData(null, "https://a.fr\nhttps://b.fr", false)]
    [InlineData(null, "javascript:alert(1)", false)]
    [InlineData(null, "", false)]
    public void Only_a_lone_link_without_title_waits_for_its_page_title(string? title, string content, bool waits) =>
        Assert.Equal(waits, Page(title, content).WantsLinkTitle);

    [Fact]
    public void The_link_title_never_replaces_one_typed_meanwhile()
    {
        var page = Page(null, "https://example.com");
        page.SetLinkTitle("  Un \n  article ", Later);
        Assert.Equal(("Un article", 2, false), (page.Title, page.Version, page.WantsLinkTitle));

        var typed = Page(null, "https://example.com");
        typed.Write("Le mien", typed.Content, null, null, Later);
        typed.SetLinkTitle("Un article", Later);
        Assert.Equal("Le mien", typed.Title);

        var unread = Page(null, "https://example.com");
        unread.SetLinkTitle(null, Later);
        Assert.Equal(("", 1, false), (unread.Title, unread.Version, unread.WantsLinkTitle));

        var longTitle = Page(null, "https://example.com");
        longTitle.SetLinkTitle(new string('a', 500), Later);
        Assert.Equal(NotePage.MaxTitleLength, longTitle.Title.Length);
    }

    [Fact]
    public void A_list_shows_the_title_else_the_first_line_and_the_line_found()
    {
        const string content = "# Potager\n\n- [ ] Semer les **fèves** avec [[Paul]]\n| Mois | Plante |\n|---|---|\nVoir [le guide](https://example.com)";
        Assert.Equal("Jardin", NoteText.NameOf("Jardin", content));
        Assert.Equal("Potager", NoteText.NameOf("", content));
        Assert.Equal("Sans titre", NoteText.NameOf("", "\n---\n"));
        Assert.Equal("Potager", NoteText.Excerpt("Jardin", content));
        Assert.Equal("Semer les fèves avec Paul", NoteText.Excerpt("", content));
        Assert.Equal("Voir le guide", NoteText.Around("Jardin", content, ["guide"]));
        Assert.Equal("Potager", NoteText.Around("Jardin", content, ["absent"]));
    }
}
