using System.Security.Cryptography;
using System.Text;
using LifeOS.Domain.Common;

namespace LifeOS.Domain.Tasks;

/// <summary>
/// A « Prêt à partir » bag (ADR 0051): a reusable checklist of things to take, with a name, an icon, a colour and optional
/// items apart. Items are ticked while packing, then reset for the next time. It is printed as a card: what was last
/// printed is remembered, so a bag whose content changed since is « à réimprimer ». Ticks are not printed.
/// </summary>
public sealed class Bag : Entity
{
    /// <summary>Material Symbols names; each has its drawing for the printed cards.</summary>
    public static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>
    {
        ["pool"] = "Piscine",
        ["fitness_center"] = "Sport",
        ["work"] = "Travail",
        ["luggage"] = "Valise",
        ["backpack"] = "Sac à dos",
        ["hiking"] = "Randonnée",
        ["beach_access"] = "Plage",
        ["child_care"] = "Enfant",
    };

    /// <summary>Dark enough for white text, on screen and on paper.</summary>
    public static readonly IReadOnlyDictionary<string, string> Colors = new Dictionary<string, string>
    {
        ["blue"] = "Bleu",
        ["orange"] = "Orange",
        ["green"] = "Vert",
        ["red"] = "Rouge",
        ["purple"] = "Violet",
        ["teal"] = "Turquoise",
        ["pink"] = "Rose",
        ["grey"] = "Gris",
    };

    /// <summary>Short enough for the coloured band of a printed card.</summary>
    public const int MaxNameLength = 40;
    public const int MaxItems = 50;

    private const string CopySuffix = " (copie)";

    private readonly List<BagItem> _items = [];

    public Guid HouseholdId { get; private set; }
    public string Name { get; private set; } = "";
    public string Icon { get; private set; } = "";
    public string Color { get; private set; } = "";
    public DateTimeOffset? ArchivedAt { get; private set; }
    /// <summary>When its card was last generated; null: never.</summary>
    public DateTimeOffset? PrintedAt { get; private set; }
    /// <summary>Fingerprint of what the last generated card shows.</summary>
    public string? PrintedContent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<BagItem> Items => _items;
    /// <summary>The items to take, then the optional ones, each in the user's order.</summary>
    public IEnumerable<BagItem> OrderedItems => _items.OrderBy(i => i.IsOptional).ThenBy(i => i.Position);
    public bool IsArchived => ArchivedAt is not null;

    /// <summary><c>never</c>, <c>stale</c> (« à réimprimer ») or <c>current</c>; undoing a change makes the card current again.</summary>
    public string CardState => PrintedContent is null ? "never" : PrintedContent == Content() ? "current" : "stale";

    private Bag() { }

    public static Bag Create(Guid householdId, string name, string icon, string color, DateTimeOffset now)
    {
        if (householdId == Guid.Empty) throw new ArgumentException("Foyer obligatoire.");
        var bag = new Bag { Id = Guid.NewGuid(), HouseholdId = householdId, CreatedAt = now };
        bag.Update(name, icon, color, now);
        return bag;
    }

    public void Update(string name, string icon, string color, DateTimeOffset now)
    {
        var text = BagItem.Clean(name);
        if (text.Length is 0 or > MaxNameLength) throw new ArgumentException($"Nom du sac obligatoire ({MaxNameLength} caractères maximum).");
        if (icon is null || !Icons.ContainsKey(icon)) throw new ArgumentException($"Icône : {string.Join(", ", Icons.Keys)}.");
        if (color is null || !Colors.ContainsKey(color)) throw new ArgumentException($"Couleur : {string.Join(", ", Colors.Keys)}.");
        Name = text;
        Icon = icon;
        Color = color;
        UpdatedAt = now;
    }

    /// <summary>
    /// Replaces the whole list, in the given order. An item given with its id keeps its tick; one without an id, or whose
    /// id is no longer in the bag, is added.
    /// </summary>
    public void ReplaceItems(IReadOnlyList<(Guid? Id, string Label, bool IsOptional)> items, DateTimeOffset now)
    {
        if (items.Count > MaxItems) throw TooMany();
        var left = _items.ToDictionary(i => i.Id);
        var kept = new List<BagItem>();
        foreach (var (id, label, optional) in items)
        {
            if (id is { } known && left.Remove(known, out var item)) item.Change(label, optional);
            else item = new BagItem(label, optional);
            kept.Add(item);
        }
        _items.RemoveAll(i => !kept.Contains(i));
        _items.AddRange(kept.Where(i => !_items.Contains(i)));
        Number(kept);
        UpdatedAt = now;
    }

    /// <param name="position">1-based place among the items of its section; the end when null.</param>
    public BagItem AddItem(string label, bool optional, int? position, DateTimeOffset now)
    {
        if (_items.Count >= MaxItems) throw TooMany();
        var item = new BagItem(label, optional);
        Place(item, position ?? int.MaxValue);
        _items.Add(item);
        UpdatedAt = now;
        return item;
    }

    /// <summary>Changes what is given; an item moved to the other section without a position goes to its end.</summary>
    public void UpdateItem(Guid itemId, string? label, bool? optional, int? position, DateTimeOffset now)
    {
        var item = Find(itemId);
        var moved = optional is { } section && section != item.IsOptional;
        item.Change(label ?? item.Label, optional ?? item.IsOptional);
        if (moved || position is not null) Place(item, position ?? int.MaxValue);
        UpdatedAt = now;
    }

    public void RemoveItem(Guid itemId, DateTimeOffset now)
    {
        _items.Remove(Find(itemId));
        Number([.. OrderedItems]);
        UpdatedAt = now;
    }

    public void SetPacked(Guid itemId, bool packed) => Find(itemId).IsPacked = packed;

    /// <summary>« Réinitialiser »: nothing is in the bag any more.</summary>
    public void Reset()
    {
        foreach (var item in _items) item.IsPacked = false;
    }

    /// <summary>A copy with the same items, nothing ticked and never printed.</summary>
    public Bag Duplicate(DateTimeOffset now)
    {
        var name = Name.Length + CopySuffix.Length <= MaxNameLength ? Name : Name[..(MaxNameLength - CopySuffix.Length)].TrimEnd();
        var copy = Create(HouseholdId, name + CopySuffix, Icon, Color, now);
        copy.ReplaceItems([.. OrderedItems.Select(i => ((Guid?)null, i.Label, i.IsOptional))], now);
        return copy;
    }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;

    public void MarkPrinted(DateTimeOffset now)
    {
        PrintedContent = Content();
        PrintedAt = now;
    }

    private string Content()
    {
        // Labels and names hold no control character (BagItem.Clean): the separators are safe.
        var text = string.Join('\n', OrderedItems.Select(i => $"{(i.IsOptional ? '+' : '-')}{i.Label}").Prepend($"{Icon}\t{Color}\t{Name}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private BagItem Find(Guid itemId) => _items.SingleOrDefault(i => i.Id == itemId) ?? throw new ArgumentException("Élément introuvable dans ce sac.");

    private void Place(BagItem item, int position)
    {
        if (position < 1) throw new ArgumentException("Position : 1 pour le premier élément de la liste.");
        var order = OrderedItems.Where(i => i != item).ToList();
        var before = item.IsOptional ? order.Count(i => !i.IsOptional) : 0;
        var section = order.Count(i => i.IsOptional == item.IsOptional);
        order.Insert(before + Math.Min(position - 1, section), item);
        Number(order);
    }

    private static void Number(IReadOnlyList<BagItem> order)
    {
        for (var i = 0; i < order.Count; i++) order[i].Position = i;
    }

    private static ArgumentException TooMany() => new($"Un sac compte au plus {MaxItems} éléments, options comprises.");
}

/// <summary>One thing to put in a bag, optional or not.</summary>
public sealed class BagItem
{
    public const int MaxLabelLength = ChecklistItem.MaxLabelLength;

    public Guid Id { get; private set; }
    public int Position { get; internal set; }
    public string Label { get; private set; } = "";
    public bool IsOptional { get; private set; }
    /// <summary>Ticked while packing, until the bag is reset.</summary>
    public bool IsPacked { get; internal set; }

    private BagItem() { }

    internal BagItem(string label, bool optional)
    {
        Id = Guid.NewGuid();
        Change(label, optional);
    }

    internal void Change(string label, bool optional)
    {
        var text = Clean(label);
        if (text.Length is 0 or > MaxLabelLength) throw new ArgumentException($"Élément obligatoire ({MaxLabelLength} caractères maximum).");
        Label = text;
        IsOptional = optional;
    }

    /// <summary>One line: line breaks and tabs become spaces.</summary>
    internal static string Clean(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
