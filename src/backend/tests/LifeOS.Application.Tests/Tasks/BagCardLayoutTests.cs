using LifeOS.Application.Tasks;

namespace LifeOS.Application.Tests.Tasks;

/// <summary>ADR 0051: where the printed bag cards go; a letter is 2.5 mm wide here.</summary>
public sealed class BagCardLayoutTests
{
    private static readonly BagCardLayout Layout = new(text => text.Length * 2.5);

    private static BagCardContent Bag(string name, int items, int options = 0) => new(name, "pool", "blue",
        [.. Enumerable.Range(1, items).Select(i => $"Élément {i}")], [.. Enumerable.Range(1, options).Select(i => $"Option {i}")]);

    private static string[] Grid(BagCardPage page)
    {
        var grid = new[] { "", "", "", "" };
        foreach (var slot in page.Slots) grid[slot.Row * 2 + slot.Column] = slot.Card.Bag?.Name ?? "vierge";
        return grid;
    }

    private static double Used(BagCard card) => BagCardLayout.Height(card.Items, card.Pitch) + (card.Options.Count == 0 ? 0
        : (card.Items.Count == 0 ? 0 : BagCardLayout.Gap) + BagCardLayout.OptionsHeight(card.Options, card.Pitch));

    [Fact]
    public void Each_page_of_fronts_is_followed_by_its_backs_with_the_columns_swapped()
    {
        var pages = Layout.Pages([Bag("A", 3), Bag("B", 3), Bag("C", 3), Bag("D", 3)], 0);
        Assert.Equal([false, true], pages.Select(p => p.IsBack));
        Assert.Equal(["A", "B", "C", "D"], Grid(pages[0]));
        Assert.Equal(["B", "A", "D", "C"], Grid(pages[1]));
    }

    [Fact]
    public void The_backs_of_an_incomplete_page_stay_behind_their_fronts()
    {
        var pages = Layout.Pages([Bag("A", 3), Bag("B", 3), Bag("C", 3), Bag("D", 3), Bag("E", 3)], 2);
        Assert.Equal([false, true, false, true], pages.Select(p => p.IsBack));
        Assert.Equal(["E", "vierge", "vierge", ""], Grid(pages[2]));
        Assert.Equal(["vierge", "E", "", "vierge"], Grid(pages[3]));

        var alone = Layout.Pages([Bag("A", 3)], 0);
        Assert.Equal(["A", "", "", ""], Grid(alone[0]));
        Assert.Equal(["", "A", "", ""], Grid(alone[1]));
        Assert.Empty(Layout.Pages([], 0));
    }

    [Fact]
    public void Every_back_is_exactly_behind_its_front_once_the_sheet_is_flipped_on_its_long_edge()
    {
        var pages = Layout.Pages([Bag("A", 40, 9), Bag("B", 2), Bag("C", 12)], 3);
        foreach (var (front, back) in pages.Chunk(2).Select(sheet => (sheet[0], sheet[1])))
        {
            Assert.Equal(front.Slots.Count, back.Slots.Count);
            foreach (var slot in front.Slots) Assert.Contains(back.Slots, b => b.Row == slot.Row && b.Column == 1 - slot.Column && ReferenceEquals(b.Card, slot.Card));
        }
    }

    [Fact]
    public void A_short_list_keeps_normal_rows_and_a_longer_one_gets_tighter_ones_on_one_card()
    {
        Assert.Equal(BagCardLayout.NormalPitch, Assert.Single(Layout.Cards(Bag("Court", 8))).Pitch);
        Assert.Equal(9, Assert.Single(Layout.Cards(Bag("Moyen", 12))).Pitch);
        Assert.Equal(BagCardLayout.TightPitch, Assert.Single(Layout.Cards(Bag("Long", 13))).Pitch);
    }

    [Theory]
    [InlineData(14, 0)]
    [InlineData(16, 3)]
    [InlineData(13, 1)]
    [InlineData(50, 0)]
    [InlineData(0, 50)]
    [InlineData(25, 25)]
    public void A_list_too_long_goes_on_on_other_cards_without_losing_reordering_or_overflowing(int items, int options)
    {
        var bag = Bag("Valise", items, options);
        var cards = Layout.Cards(bag);
        Assert.True(cards.Count > 1);
        Assert.Equal(Enumerable.Range(1, cards.Count), cards.Select(c => c.Number));
        Assert.All(cards, card =>
        {
            Assert.Equal(cards.Count, card.Count);
            Assert.True(card.Items.Count + card.Options.Count > 0);
            Assert.InRange(Used(card), 0, BagCardLayout.Room);
        });
        Assert.Equal(bag.Items, cards.SelectMany(c => c.Items).Select(r => string.Join(' ', r.Lines)));
        Assert.Equal(bag.Options, cards.SelectMany(c => c.Options).Select(r => string.Join(' ', r.Lines)));
    }

    [Fact]
    public void The_options_stay_together_when_they_fit_on_one_card()
    {
        var cards = Layout.Cards(Bag("Valise", 13, 4));
        Assert.Equal([(13, 0), (0, 4)], cards.Select(c => (c.Items.Count, c.Options.Count)));
    }

    [Fact]
    public void An_item_on_several_lines_is_never_cut_between_two_cards()
    {
        var label = string.Join(' ', Enumerable.Repeat("réservation", 12));
        var bag = new BagCardContent("Voyage", "luggage", "red", [.. Enumerable.Range(1, 9).Select(i => $"{i} {label}")], []);
        var cards = Layout.Cards(bag);
        Assert.True(cards.Count > 1);
        Assert.All(cards, card => Assert.InRange(Used(card), 0, BagCardLayout.Room));
        Assert.Equal(bag.Items, cards.SelectMany(c => c.Items).Select(r => string.Join(' ', r.Lines)));
    }

    [Fact]
    public void Text_breaks_between_words_and_inside_a_word_only_when_it_is_wider_than_the_line()
    {
        static double Width(string text) => text.Length;
        Assert.Equal(["Sac pour", "le linge", "sale"], BagCardLayout.Wrap("Sac pour le linge sale", 8, Width));
        Assert.Equal(["Un", "anticons", "titutionn", "el"], BagCardLayout.Wrap("Un anticonstitutionnel", 9, t => t.StartsWith('a') ? t.Length + 1 : t.Length));
    }
}
