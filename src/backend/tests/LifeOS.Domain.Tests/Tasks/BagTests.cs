using LifeOS.Domain.Tasks;

namespace LifeOS.Domain.Tests.Tasks;

public sealed class BagTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static Bag Pool(params string[] items)
    {
        var bag = Bag.Create(Guid.NewGuid(), "Sac de piscine", "pool", "blue", Now);
        bag.ReplaceItems([.. items.Select(i => ((Guid?)null, i, false))], Now);
        return bag;
    }

    private static IEnumerable<string> Labels(Bag bag) => bag.OrderedItems.Select(i => i.Label);

    [Fact]
    public void A_bag_needs_a_short_name_a_known_icon_and_a_known_colour()
    {
        Assert.Throws<ArgumentException>(() => Bag.Create(Guid.NewGuid(), " ", "pool", "blue", Now));
        Assert.Throws<ArgumentException>(() => Bag.Create(Guid.NewGuid(), new string('a', Bag.MaxNameLength + 1), "pool", "blue", Now));
        Assert.Throws<ArgumentException>(() => Bag.Create(Guid.NewGuid(), "Sac", "rocket", "blue", Now));
        Assert.Throws<ArgumentException>(() => Bag.Create(Guid.NewGuid(), "Sac", "pool", "#1565c0", Now));
    }

    [Fact]
    public void Optional_items_come_last_and_items_move_inside_their_section()
    {
        var bag = Pool("Maillot", "Bonnet");
        bag.AddItem("Palmes", true, null, Now);
        bag.AddItem("Lunettes", false, 1, Now);
        bag.AddItem("Serviette", false, null, Now);
        Assert.Equal(["Lunettes", "Maillot", "Bonnet", "Serviette", "Palmes"], Labels(bag));

        bag.UpdateItem(bag.Items.Single(i => i.Label == "Serviette").Id, "Grande serviette", null, 2, Now);
        Assert.Equal(["Lunettes", "Grande serviette", "Maillot", "Bonnet", "Palmes"], Labels(bag));
        bag.UpdateItem(bag.Items.Single(i => i.Label == "Lunettes").Id, null, true, null, Now);
        Assert.Equal(["Grande serviette", "Maillot", "Bonnet", "Palmes", "Lunettes"], Labels(bag));
        bag.RemoveItem(bag.Items.Single(i => i.Label == "Maillot").Id, Now);
        Assert.Equal([0, 1, 2, 3], bag.OrderedItems.Select(i => i.Position));
        Assert.Throws<ArgumentException>(() => bag.AddItem("Trop tôt", false, 0, Now));
        Assert.Throws<ArgumentException>(() => bag.RemoveItem(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Replacing_the_list_keeps_the_ticks_of_the_items_that_stay()
    {
        var bag = Pool("Maillot", "Bonnet", "Lunettes");
        var (suit, cap) = (bag.Items[0].Id, bag.Items[1].Id);
        bag.SetPacked(suit, true);
        bag.SetPacked(cap, true);
        bag.ReplaceItems([(null, "Serviette", false), (suit, "Maillot de bain", false), (Guid.NewGuid(), "Retiré entre-temps", false)], Now);
        Assert.Equal(["Serviette", "Maillot de bain", "Retiré entre-temps"], Labels(bag));
        Assert.Equal(suit, Assert.Single(bag.Items, i => i.IsPacked).Id);
        bag.Reset();
        Assert.DoesNotContain(bag.Items, i => i.IsPacked);
    }

    [Fact]
    public void A_bag_holds_fifty_items_at_most()
    {
        var bag = Pool([.. Enumerable.Range(1, Bag.MaxItems).Select(i => $"Élément {i}")]);
        Assert.Throws<ArgumentException>(() => bag.AddItem("Un de trop", false, null, Now));
        Assert.Throws<ArgumentException>(() => bag.ReplaceItems([.. Enumerable.Repeat(((Guid?)null, "Élément", false), Bag.MaxItems + 1)], Now));
    }

    [Fact]
    public void A_card_is_to_print_again_when_what_it_shows_changed_and_only_then()
    {
        var bag = Pool("Maillot", "Bonnet");
        Assert.Equal("never", bag.CardState);
        bag.MarkPrinted(Now);
        Assert.Equal("current", bag.CardState);

        bag.SetPacked(bag.Items[0].Id, true);
        Assert.Equal("current", bag.CardState);

        bag.Update(bag.Name, bag.Icon, "red", Now);
        Assert.Equal("stale", bag.CardState);
        bag.Update(bag.Name, bag.Icon, "blue", Now);
        Assert.Equal("current", bag.CardState);

        var cap = bag.Items.Single(i => i.Label == "Bonnet").Id;
        bag.UpdateItem(cap, null, null, 1, Now);
        Assert.Equal("stale", bag.CardState);
        bag.UpdateItem(cap, null, null, 2, Now);
        Assert.Equal("current", bag.CardState);
        bag.UpdateItem(cap, null, true, null, Now);
        Assert.Equal("stale", bag.CardState);
    }

    [Fact]
    public void A_copy_has_the_same_items_unticked_and_was_never_printed()
    {
        var bag = Pool("Maillot", "Bonnet");
        bag.AddItem("Palmes", true, null, Now);
        bag.SetPacked(bag.Items[0].Id, true);
        bag.MarkPrinted(Now);
        var copy = bag.Duplicate(Now);
        Assert.Equal(("Sac de piscine (copie)", "pool", "blue", "never"), (copy.Name, copy.Icon, copy.Color, copy.CardState));
        Assert.Equal(Labels(bag), Labels(copy));
        Assert.DoesNotContain(copy.Items, i => i.IsPacked || bag.Items.Any(other => other.Id == i.Id));
        bag.Update(new string('a', Bag.MaxNameLength), bag.Icon, bag.Color, Now);
        Assert.Equal(Bag.MaxNameLength, bag.Duplicate(Now).Name.Length);
    }
}
