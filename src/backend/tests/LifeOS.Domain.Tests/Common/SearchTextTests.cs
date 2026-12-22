using LifeOS.Domain.Common;

namespace LifeOS.Domain.Tests.Common;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("  ", true)]
    [InlineData("ÉTÉ", true)]
    [InlineData("l'ete sagan", true)]
    [InlineData("sagan ete", true)]
    [InlineData("ete dune", false)]
    public void Every_word_is_searched_without_case_accents_or_punctuation(string? query, bool found) =>
        Assert.Equal(found, SearchText.Matches(query, ["L’Été", null, "Françoise Sagan"]));

    [Fact]
    public void Compact_compares_whole_names() =>
        Assert.Equal(SearchText.Compact("Les Aventuriers du Rail : Europe"), SearchText.Compact("les aventuriers du rail - europe"));
}
