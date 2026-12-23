using LifeOS.Domain.Notes;

namespace LifeOS.Domain.Tests.Notes;

/// <summary>ADR 0046: the links written in a note.</summary>
public sealed class WikiLinksTests
{
    private static readonly Guid Id = Guid.Parse("3f2a8b1c-0000-4000-8000-000000000001");

    [Fact]
    public void Links_are_read_with_or_without_their_id()
    {
        var links = WikiLinks.Read($"Voir [[{Id}|Jardin]] et [[Potager d'été]], pas [[]] ni [[ ]] ni [un lien](https://a.fr).");
        Assert.Equal([new WikiLink(Id, "Jardin"), new WikiLink(null, "Potager d'été")], links);
    }

    [Fact]
    public void Code_holds_no_link()
    {
        const string text = "`[[A]]` puis [[B]] puis ``x ` [[C]]``\n```bash\nif [[ -f x ]]; then\n~~~\n```\n[[D]]\n~~~~\n[[E]]\n~~~\n[[F]]";
        Assert.Equal(["B", "D"], WikiLinks.Read(text).Select(l => l.Title));
    }

    [Fact]
    public void Rewriting_changes_only_the_links()
    {
        const string text = "a [[Jardin]] b `[[Jardin]]`\n[[Autre]]";
        Assert.Equal($"a [[{Id}|Jardin (sud) / est]] b `[[Jardin]]`\n[[Autre]]",
            WikiLinks.Rewrite(text, link => link.Title == "Jardin" ? new WikiLink(Id, "Jardin [sud] | est") : link));
        Assert.Equal("a Jardin b", WikiLinks.Plain($"a [[{Id}|Jardin]] b"));
    }

    [Fact]
    public void Titles_compare_without_case_nor_extra_spaces_but_with_accents()
    {
        Assert.Equal(WikiLinks.KeyOf("L'Été  au jardin "), WikiLinks.KeyOf("l’été au jardin"));
        Assert.NotEqual(WikiLinks.KeyOf("Été"), WikiLinks.KeyOf("Ete"));
    }
}
