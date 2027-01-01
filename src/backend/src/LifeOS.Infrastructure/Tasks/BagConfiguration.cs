using LifeOS.Domain.Households;
using LifeOS.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Tasks;

internal sealed class BagConfiguration : IEntityTypeConfiguration<Bag>
{
    public void Configure(EntityTypeBuilder<Bag> builder)
    {
        builder.ToTable("bags", TasksSchema.Name, t =>
            t.HasCheckConstraint("ck_bag_printed", "(\"PrintedAt\" IS NULL) = (\"PrintedContent\" IS NULL)"));
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(Bag.MaxNameLength).IsRequired();
        builder.Property(b => b.Icon).HasMaxLength(30).IsRequired();
        builder.Property(b => b.Color).HasMaxLength(20).IsRequired();
        builder.Property(b => b.PrintedContent).HasMaxLength(64);
        builder.Ignore(b => b.OrderedItems);
        builder.Ignore(b => b.IsArchived);
        builder.Ignore(b => b.CardState);
        builder.HasOne<Household>().WithMany().HasForeignKey(b => b.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(b => b.HouseholdId);
        builder.OwnsMany(b => b.Items, items =>
        {
            items.ToTable("bag_items", TasksSchema.Name);
            items.WithOwner().HasForeignKey("BagId");
            items.HasKey(i => i.Id);
            items.Property(i => i.Id).ValueGeneratedNever();
            items.Property(i => i.Label).HasMaxLength(BagItem.MaxLabelLength).IsRequired();
            // Not unique: items are reordered in place.
            items.HasIndex("BagId", nameof(BagItem.Position));
        });
        builder.Navigation(b => b.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
