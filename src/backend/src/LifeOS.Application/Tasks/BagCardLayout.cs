namespace LifeOS.Application.Tasks;

/// <summary>What a bag's card prints (ADR 0051).</summary>
public sealed record BagCardContent(string Name, string Icon, string Color, IReadOnlyList<string> Items, IReadOnlyList<string> Options);

/// <summary>An item as printed: its lines, never cut between two cards.</summary>
public sealed record BagCardRow(IReadOnlyList<string> Lines);

/// <summary>One card, the size of a bank card. A blank one, to fill by hand, has no bag.</summary>
/// <param name="Pitch">Height in mm of a one-line item.</param>
/// <param name="Number">1 for the first card of its bag, out of <paramref name="Count"/>.</param>
public sealed record BagCard(BagCardContent? Bag, double Pitch, IReadOnlyList<BagCardRow> Items, IReadOnlyList<BagCardRow> Options, int Number, int Count)
{
    public static readonly BagCard Blank = new(null, BagCardLayout.NormalPitch, [], [], 1, 1);
}

/// <summary>A card's place on the A4 page, from the top left: 5 rows of 2, the cards lying on their side.</summary>
public sealed record BagCardSlot(int Row, int Column, BagCard Card);

/// <summary>One side of an A4 sheet: the lists, or the coloured backs.</summary>
public sealed record BagCardPage(bool IsBack, IReadOnlyList<BagCardSlot> Slots);

/// <summary>
/// Where everything goes on the printed cards, in mm, without drawing anything: ten cards of the size of a bank card
/// per A4 portrait page, lying on their side in its middle, each page of fronts followed by its backs with the columns swapped, so that they match when printed on both
/// sides and flipped on the long edge.
/// A long list gets slightly tighter rows first, then goes on on another card.
/// </summary>
/// <param name="width">Width in mm of a text printed as an item.</param>
public sealed class BagCardLayout(Func<string, double> width)
{
    public const double CardWidth = 54;
    public const double CardHeight = 85.6;
    public const double Band = 12;
    public const double Margin = 4;
    /// <summary>From the band to the first row.</summary>
    public const double Top = 2;
    public const double TextIndent = 5;
    /// <summary>Size in points of the items.</summary>
    public const double TextSize = 8;
    public const double NormalPitch = 6;
    public const double TightPitch = 4.5;
    public const double LineHeight = 3.3;
    public const double Gap = 2.5;
    public const double OptionInset = 1.5;
    public const double OptionHeader = 4.5;
    public const double OptionFooter = 1;
    /// <summary>Height left for the rows.</summary>
    public const double Room = CardHeight - Band - Top - Margin;
    public const int Columns = 2;
    public const int Rows = 5;
    public const int CardsPerPage = Columns * Rows;
    public const double PageWidth = 210;
    public const double PageHeight = 297;
    /// <summary>White around the cards, the same on both sides so that the backs match.</summary>
    public const double PageLeft = (PageWidth - Columns * CardHeight) / 2;
    public const double PageTop = (PageHeight - Rows * CardWidth) / 2;

    private static readonly double[] Pitches = [NormalPitch, 5.25, TightPitch];

    public static double ItemWidth => CardWidth - 2 * Margin - TextIndent;
    public static double OptionWidth => ItemWidth - 2 * OptionInset;

    public static double Height(IEnumerable<BagCardRow> rows, double pitch) => rows.Sum(row => pitch + (row.Lines.Count - 1) * LineHeight);

    /// <summary>Height of the framed « En option » section.</summary>
    public static double OptionsHeight(IEnumerable<BagCardRow> rows, double pitch) => OptionHeader + Height(rows, pitch) + OptionFooter;

    /// <summary>Every page to print: a page of fronts, its backs, then the next sheet.</summary>
    public IReadOnlyList<BagCardPage> Pages(IEnumerable<BagCardContent> bags, int blankCards) =>
        Impose([.. bags.SelectMany(Cards), .. Enumerable.Repeat(BagCard.Blank, blankCards)]);

    public static IReadOnlyList<BagCardPage> Impose(IReadOnlyList<BagCard> cards) =>
        [.. cards.Chunk(CardsPerPage).SelectMany(sheet => new[] { Side(sheet, false), Side(sheet, true) })];

    /// <summary>The cards of a bag: one if its list fits, else as many as needed.</summary>
    public IReadOnlyList<BagCard> Cards(BagCardContent bag)
    {
        var items = bag.Items.Select(item => new BagCardRow(Wrap(item, ItemWidth))).ToList();
        var options = bag.Options.Select(option => new BagCardRow(Wrap(option, OptionWidth))).ToList();
        foreach (var pitch in Pitches)
            if (Total(items, options, pitch) <= Room) return [new BagCard(bag, pitch, items, options, 1, 1)];
        var parts = Split(items, options);
        return [.. parts.Select((part, index) => new BagCard(bag, TightPitch, part.Items, part.Options, index + 1, parts.Count))];
    }

    private static List<(List<BagCardRow> Items, List<BagCardRow> Options)> Split(List<BagCardRow> items, List<BagCardRow> options)
    {
        var cards = new List<(List<BagCardRow> Items, List<BagCardRow> Options)> { ([], []) };
        foreach (var item in items)
        {
            if (cards[^1].Items.Count > 0 && Height(cards[^1].Items, TightPitch) + Height([item], TightPitch) > Room) cards.Add(([], []));
            cards[^1].Items.Add(item);
        }
        if (options.Count == 0) return cards;
        // The options stay together when they fit on a card, under the last items or on their own.
        if (Total(cards[^1].Items, options, TightPitch) <= Room)
        {
            cards[^1].Options.AddRange(options);
            return cards;
        }
        if (cards[^1].Items.Count > 0) cards.Add(([], []));
        foreach (var option in options)
        {
            if (cards[^1].Options.Count > 0 && OptionsHeight([.. cards[^1].Options, option], TightPitch) > Room) cards.Add(([], []));
            cards[^1].Options.Add(option);
        }
        return cards;
    }

    private static double Total(List<BagCardRow> items, List<BagCardRow> options, double pitch) =>
        Height(items, pitch) + (options.Count == 0 ? 0 : (items.Count == 0 ? 0 : Gap) + OptionsHeight(options, pitch));

    /// <summary>
    /// The tops of the fronts point to the right edge: read with that edge up, the cards go from left to right, then down.
    /// </summary>
    private static BagCardPage Side(BagCard[] sheet, bool back) => new(back,
        [.. sheet.Select((card, index) => new BagCardSlot(index % Rows, back ? index / Rows : Columns - 1 - index / Rows, card))]);

    private List<string> Wrap(string text, double room) => Wrap(text, room, width);

    /// <summary>Breaks a text between its words, and inside a word only when it is wider than the line.</summary>
    public static List<string> Wrap(string text, double room, Func<string, double> width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (width(longer) <= room)
            {
                line = longer;
                continue;
            }
            if (line.Length > 0) lines.Add(line);
            line = word;
            while (width(line) > room && line.Length > 1)
            {
                var cut = line.Length - 1;
                while (cut > 1 && width(line[..cut]) > room) cut--;
                lines.Add(line[..cut]);
                line = line[cut..];
            }
        }
        lines.Add(line);
        return lines;
    }
}
