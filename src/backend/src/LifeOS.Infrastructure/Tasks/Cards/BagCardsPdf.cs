using System.Globalization;
using System.Text;
using LifeOS.Application.Tasks;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace LifeOS.Infrastructure.Tasks.Cards;

/// <summary>
/// Draws the cards placed by <see cref="BagCardLayout"/> in a PDF (ADR 0051): A4 portrait, fronts then backs, to print on both
/// sides at 100 % and flip on the long edge. Built in memory on demand, never stored.
/// </summary>
public static class BagCardsPdf
{
    private const double Box = 2.8;
    private const double CornerRadius = 1.4;

    private static readonly Dictionary<string, XColor> Colors = new()
    {
        ["blue"] = Rgb(0x1565c0),
        ["orange"] = Rgb(0xc75000),
        ["green"] = Rgb(0x2e7d32),
        ["red"] = Rgb(0xc62828),
        ["purple"] = Rgb(0x6a1b9a),
        ["teal"] = Rgb(0x00707a),
        ["pink"] = Rgb(0xad1457),
        ["grey"] = Rgb(0x455a64),
    };
    private static readonly XBrush Ink = new XSolidBrush(Rgb(0x1d1c14));
    private static readonly XColor Pencil = Rgb(0x7a776d);

    static BagCardsPdf() => GlobalFontSettings.FontResolver = new InterFonts();

    /// <summary>The colours and icons that can be drawn; the tests check them against the domain's.</summary>
    public static IEnumerable<string> ColorCodes => Colors.Keys;
    public static IEnumerable<string> IconCodes => BagIconPaths.All.Keys;

    public static byte[] Render(IEnumerable<BagCardContent> bags, int blankCards)
    {
        using var document = new PdfDocument();
        document.Info.Title = "Prêt à partir";
        using var measure = Measure();
        foreach (var page in Layout(measure).Pages(bags.Select(Printable), blankCards))
        {
            var sheet = document.AddPage();
            sheet.Width = XUnit.FromMillimeter(BagCardLayout.PageWidth);
            sheet.Height = XUnit.FromMillimeter(BagCardLayout.PageHeight);
            using var g = XGraphics.FromPdfPage(sheet);
            foreach (var slot in page.Slots)
            {
                var state = g.Save();
                // On its side: a front's top to the right, a back's to the left, the same edge of the paper once flipped.
                g.TranslateTransform(Mm(BagCardLayout.PageLeft + (slot.Column + (page.IsBack ? 0 : 1)) * BagCardLayout.CardHeight),
                    Mm(BagCardLayout.PageTop + (slot.Row + (page.IsBack ? 1 : 0)) * BagCardLayout.CardWidth));
                g.RotateTransform(page.IsBack ? -90 : 90);
                DrawCard(g, slot.Card, page.IsBack);
                g.Restore(state);
            }
            DrawCuts(g);
        }
        using var stream = new MemoryStream();
        document.Save(stream, false);
        return stream.ToArray();
    }

    /// <summary>How many cards the list of a bag takes.</summary>
    public static int CountCards(BagCardContent bag)
    {
        using var measure = Measure();
        return Layout(measure).Cards(Printable(bag)).Count;
    }

    private static XGraphics Measure() => XGraphics.CreateMeasureContext(new XSize(1000, 1000), XGraphicsUnit.Point, XPageDirection.Downwards);

    private static BagCardLayout Layout(XGraphics measure)
    {
        var font = Font(BagCardLayout.TextSize);
        return new BagCardLayout(text => Width(measure, text, font));
    }

    private static void DrawCard(XGraphics g, BagCard card, bool back)
    {
        switch (card.Bag, back)
        {
            case (null, false): DrawBlankFront(g); break;
            case (null, true): Frame(g, new XPen(Pencil, 1), 3.5, 3.5, BagCardLayout.CardWidth - 7, BagCardLayout.CardHeight - 7); break;
            case ({ } bag, false): DrawFront(g, card, bag); break;
            case ({ } bag, true): DrawBack(g, card, bag); break;
        }
    }

    private static void DrawFront(XGraphics g, BagCard card, BagCardContent bag)
    {
        const double margin = BagCardLayout.Margin;
        const double TitleIndent = 9;
        var color = Colors[bag.Color];
        Fill(g, color, BagCardLayout.Band);
        DrawIcon(g, bag.Icon, margin, BagCardLayout.Band / 2 - 3.5, 7);
        var room = BagCardLayout.CardWidth - 2 * margin - TitleIndent - (card.Count > 1 ? 7 : 0);
        var (title, font) = FitTitle(g, bag.Name, room);
        var lineHeight = font.Size * 0.41;
        for (var i = 0; i < title.Count; i++)
            Text(g, title[i], font, XBrushes.White, margin + TitleIndent, BagCardLayout.Band / 2 + (i - (title.Count - 1) / 2.0) * lineHeight);
        if (card.Count > 1)
        {
            var number = $"{card.Number}/{card.Count}";
            var small = Font(7, bold: true);
            Text(g, number, small, XBrushes.White, BagCardLayout.CardWidth - margin - Width(g, number, small), BagCardLayout.Band / 2);
        }

        var y = DrawRows(g, card.Items, margin, BagCardLayout.Band + BagCardLayout.Top, card.Pitch, color);
        if (card.Options.Count == 0) return;
        if (card.Items.Count > 0) y += BagCardLayout.Gap;
        DrawOptionsFrame(g, color, y, BagCardLayout.OptionsHeight(card.Options, card.Pitch));
        DrawRows(g, card.Options, margin + BagCardLayout.OptionInset, y + BagCardLayout.OptionHeader, card.Pitch, color);
    }

    private static void DrawBack(XGraphics g, BagCard card, BagCardContent bag)
    {
        const double iconSize = 28;
        Fill(g, Colors[bag.Color], BagCardLayout.CardHeight);
        DrawIcon(g, bag.Icon, (BagCardLayout.CardWidth - iconSize) / 2, BagCardLayout.CardHeight / 2 - 25, iconSize);
        var font = Font(14, bold: true);
        var y = BagCardLayout.CardHeight / 2 + 12;
        foreach (var line in Wrap(g, bag.Name, font, BagCardLayout.CardWidth - 2 * BagCardLayout.Margin))
        {
            Centred(g, line, font, y);
            y += 6;
        }
        if (card.Count > 1) Centred(g, $"{card.Number}/{card.Count}", Font(9, bold: true), y);
    }

    private static void DrawBlankFront(XGraphics g)
    {
        const double margin = BagCardLayout.Margin;
        const double pitch = BagCardLayout.NormalPitch;
        var pen = new XPen(Pencil, 0.8);
        Frame(g, pen, margin - 0.5, 3.5, BagCardLayout.CardWidth - 2 * margin + 1, BagCardLayout.Band - 3.5);
        var y = BagCardLayout.Band + BagCardLayout.Top;
        for (var i = 0; i < 7; i++, y += pitch) Line(margin, y, BagCardLayout.CardWidth - margin);
        y += BagCardLayout.Gap;
        DrawOptionsFrame(g, Pencil, y, BagCardLayout.OptionHeader + 2 * pitch + BagCardLayout.OptionFooter);
        y += BagCardLayout.OptionHeader;
        for (var i = 0; i < 2; i++, y += pitch)
            Line(margin + BagCardLayout.OptionInset, y, BagCardLayout.CardWidth - margin - BagCardLayout.OptionInset);

        void Line(double x, double top, double end)
        {
            DrawBox(g, Pencil, x, top + pitch / 2);
            var bottom = top + pitch / 2 + Box / 2;
            g.DrawLine(new XPen(Pencil, 0.4), Mm(x + BagCardLayout.TextIndent), Mm(bottom), Mm(end), Mm(bottom));
        }
    }

    private static double DrawRows(XGraphics g, IReadOnlyList<BagCardRow> rows, double x, double y, double pitch, XColor color)
    {
        var font = Font(BagCardLayout.TextSize);
        foreach (var row in rows)
        {
            DrawBox(g, color, x, y + pitch / 2);
            for (var i = 0; i < row.Lines.Count; i++)
                Text(g, row.Lines[i], font, Ink, x + BagCardLayout.TextIndent, y + pitch / 2 + i * BagCardLayout.LineHeight);
            y += BagCardLayout.Height([row], pitch);
        }
        return y;
    }

    private static void DrawOptionsFrame(XGraphics g, XColor color, double y, double height)
    {
        Frame(g, new XPen(color, 0.8), BagCardLayout.Margin - 0.5, y, BagCardLayout.CardWidth - 2 * BagCardLayout.Margin + 1, height);
        Text(g, "En option", Font(6.5, bold: true), new XSolidBrush(color), BagCardLayout.Margin + BagCardLayout.OptionInset, y + 2.6);
    }

    /// <summary>Dashed cut lines around the cards, from edge to edge of the page, on a white line so that they show on the coloured backs.</summary>
    private static void DrawCuts(XGraphics g)
    {
        var dashes = new XPen(Rgb(0x49473e), 0.7) { DashStyle = XDashStyle.Custom, DashPattern = [5.7, 4.3] };
        foreach (var pen in new[] { new XPen(XColors.White, 1.6), dashes })
        {
            for (var column = 0; column <= BagCardLayout.Columns; column++)
            {
                var x = Mm(BagCardLayout.PageLeft + column * BagCardLayout.CardHeight);
                g.DrawLine(pen, x, 0, x, Mm(BagCardLayout.PageHeight));
            }
            for (var row = 0; row <= BagCardLayout.Rows; row++)
            {
                var y = Mm(BagCardLayout.PageTop + row * BagCardLayout.CardWidth);
                g.DrawLine(pen, 0, y, Mm(BagCardLayout.PageWidth), y);
            }
        }
    }

    private static void DrawIcon(XGraphics g, string icon, double x, double y, double size)
    {
        var scale = Mm(size) / BagIconPaths.Box;
        XPoint At(double[] n, int i) => new(Mm(x) + n[i] * scale, Mm(y) + (n[i + 1] + BagIconPaths.Box) * scale);
        var path = new XGraphicsPath { FillMode = XFillMode.Winding };
        var last = new XPoint();
        var start = last;
        foreach (var command in Commands(BagIconPaths.All[icon]))
        {
            var (code, n) = command;
            switch (code)
            {
                case 'M':
                    path.StartFigure();
                    start = last = At(n, 0);
                    break;
                case 'L':
                    path.AddLine(last, At(n, 0));
                    last = At(n, 0);
                    break;
                case 'Q':
                    var (control, end) = (At(n, 0), At(n, 2));
                    path.AddBezier(last, Third(last, control), Third(end, control), end);
                    last = end;
                    break;
                case 'C':
                    path.AddBezier(last, At(n, 0), At(n, 2), At(n, 4));
                    last = At(n, 4);
                    break;
                case 'Z':
                    path.CloseFigure();
                    last = start;
                    break;
            }
        }
        g.DrawPath(XBrushes.White, path);

        // A quadratic curve as a cubic one: each control point is two thirds of the way to the quadratic one.
        static XPoint Third(XPoint from, XPoint to) => new(from.X + (to.X - from.X) * 2 / 3, from.Y + (to.Y - from.Y) * 2 / 3);
    }

    private static IEnumerable<(char Code, double[] Numbers)> Commands(string path)
    {
        for (var i = 0; i < path.Length;)
        {
            var end = path.IndexOfAny(['M', 'L', 'Q', 'C', 'Z'], i + 1);
            if (end < 0) end = path.Length;
            yield return (path[i], [.. path[(i + 1)..end].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => double.Parse(n, CultureInfo.InvariantCulture))]);
            i = end;
        }
    }

    /// <summary>The title on two lines at most, smaller when its name is long.</summary>
    private static (List<string> Lines, XFont Font) FitTitle(XGraphics g, string name, double room)
    {
        for (var size = 11.0; ; size -= 1)
        {
            var font = Font(size, bold: true);
            var lines = Wrap(g, name, font, room);
            if (lines.Count <= 2 || size <= 5) return (lines, font);
        }
    }

    private static List<string> Wrap(XGraphics g, string text, XFont font, double room) => BagCardLayout.Wrap(text, room, t => Width(g, t, font));

    private static void DrawBox(XGraphics g, XColor color, double x, double middle) =>
        g.DrawRoundedRectangle(new XPen(color, 0.8), Mm(x), Mm(middle - Box / 2), Mm(Box), Mm(Box), 2.6, 2.6);

    private static void Frame(XGraphics g, XPen pen, double x, double y, double width, double height) =>
        g.DrawRoundedRectangle(pen, Mm(x), Mm(y), Mm(width), Mm(height), Mm(2 * CornerRadius), Mm(2 * CornerRadius));

    private static void Fill(XGraphics g, XColor color, double height) =>
        g.DrawRectangle(new XSolidBrush(color), 0, 0, Mm(BagCardLayout.CardWidth), Mm(height));

    /// <summary>Writes a line whose capitals are centred on <paramref name="middle"/>.</summary>
    private static void Text(XGraphics g, string text, XFont font, XBrush brush, double x, double middle) =>
        g.DrawString(text, font, brush, Mm(x), Mm(middle) + font.Size * 0.36, XStringFormats.BaseLineLeft);

    private static void Centred(XGraphics g, string text, XFont font, double middle) =>
        Text(g, text, font, XBrushes.White, (BagCardLayout.CardWidth - Width(g, text, font)) / 2, middle);

    private static double Width(XGraphics g, string text, XFont font) => XUnit.FromPoint(g.MeasureString(text, font).Width).Millimeter;

    private static double Mm(double value) => XUnit.FromMillimeter(value).Point;

    private static XFont Font(double size, bool bold = false) => new(InterFonts.Family, size, bold ? XFontStyleEx.Bold : XFontStyleEx.Regular);

    private static XColor Rgb(int value) => XColor.FromArgb(value >> 16 & 0xff, value >> 8 & 0xff, value & 0xff);

    private static BagCardContent Printable(BagCardContent bag) => bag with
    {
        Name = Printable(bag.Name),
        Items = [.. bag.Items.Select(Printable)],
        Options = [.. bag.Options.Select(Printable)],
    };

    /// <summary>Keeps what the embedded font can write: another accented letter loses its accent, an emoji is left out.</summary>
    internal static string Printable(string text)
    {
        var result = new StringBuilder();
        foreach (var letter in text.Normalize(NormalizationForm.FormC))
        {
            if (InterFonts.Has(letter)) result.Append(letter);
            else if (!char.IsSurrogate(letter) && letter.ToString().Normalize(NormalizationForm.FormD)[0] is var plain && InterFonts.Has(plain)) result.Append(plain);
        }
        return string.Join(' ', result.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Inter, embedded in the assembly: a container has no fonts.</summary>
    private sealed class InterFonts : IFontResolver
    {
        public const string Family = "Inter";

        /// <summary>The characters of the embedded files (Inter's latin subset), without the invisible ones.</summary>
        public static bool Has(char letter) => letter is >= ' ' and <= '~' or >= '\u00a0' and <= '\u00ff' and not '\u00ad'
            or 'Œ' or 'œ' or '€' or '™' or '−' or >= '\u2010' and <= '\u2014' or >= '\u2018' and <= '\u201a' or >= '\u201c' and <= '\u201e' or '\u2022' or '\u2026' or '\u2039' or '\u203a';

        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            familyName == Family ? new FontResolverInfo(isBold ? "Inter-Bold.ttf" : "Inter-Regular.ttf") : null;

        public byte[]? GetFont(string faceName)
        {
            using var stream = typeof(InterFonts).Assembly.GetManifestResourceStream(faceName);
            if (stream is null) return null;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }
}
