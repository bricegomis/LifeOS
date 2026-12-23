using System.Text.Json;
using LifeOS.Domain.Food.Foods;
using LifeOS.Domain.Food.Meals;
using LifeOS.Domain.Food.Recipes;
using LifeOS.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Food.Meals;

internal sealed class MealContentConfiguration : IEntityTypeConfiguration<MealContent>
{
    public void Configure(EntityTypeBuilder<MealContent> builder)
    {
        builder.ToTable("meal_contents", FoodSchema.Name);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.Id, c.HouseholdId });
        builder.HasOne<Household>().WithMany().HasForeignKey(c => c.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.HouseholdId);

        builder.OwnsMany(c => c.Elements, elements =>
        {
            elements.ToTable("meal_elements", FoodSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_meal_element_kind",
                    "(\"Kind\" = 'dish' AND \"DishId\" IS NOT NULL AND \"FoodItemId\" IS NULL) OR " +
                    "(\"Kind\" = 'food' AND \"FoodItemId\" IS NOT NULL AND \"DishId\" IS NULL) OR " +
                    "(\"Kind\" = 'text' AND \"Text\" IS NOT NULL AND \"DishId\" IS NULL AND \"FoodItemId\" IS NULL) OR " +
                    "(\"Kind\" = 'choose' AND \"Role\" IS NOT NULL AND \"DishId\" IS NULL AND \"FoodItemId\" IS NULL)");
                t.HasCheckConstraint("ck_meal_element_share", "\"Share\" IS NULL OR (\"Kind\" = 'dish' AND \"Share\" > 0 AND \"Share\" <= 1)");
            });
            elements.WithOwner().HasForeignKey("ContentId");
            elements.HasKey(e => e.Id);
            elements.Property(e => e.Id).ValueGeneratedNever();
            elements.Property(e => e.Kind).HasMaxLength(10).IsRequired();
            elements.Property(e => e.Role).HasMaxLength(20);
            elements.Property(e => e.Text).HasMaxLength(MealElement.MaxTextLength);
            elements.Property(e => e.ReadyNote).HasMaxLength(MealElement.MaxReadyNoteLength);
            elements.Property(e => e.Share).HasPrecision(5, 4);
            elements.Property(e => e.Quantity).HasPrecision(16, 6);
            elements.Property(e => e.Unit).HasMaxLength(10);
            elements.Property(e => e.EstimatedCost).HasPrecision(8, 2);
            elements.Property(e => e.EstimateNote).HasMaxLength(MealElement.MaxEstimateNoteLength);
            elements.Property(e => e.SnapshotName).HasMaxLength(300);
            // Real links to the household's library, never matched by name; a planned food is archived, not deleted.
            elements.HasOne<MealDish>().WithMany().HasForeignKey(e => new { e.DishId, e.HouseholdId })
                .HasPrincipalKey(d => new { d.Id, d.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
            elements.HasOne<FoodItem>().WithMany().HasForeignKey(e => new { e.FoodItemId, e.HouseholdId })
                .HasPrincipalKey(f => new { f.Id, f.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
            elements.HasIndex(e => e.DishId);
            elements.HasIndex(e => e.FoodItemId);
        });
        builder.Navigation(c => c.Elements).HasField("_elements").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class MealDishConfiguration : IEntityTypeConfiguration<MealDish>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<MealDish> builder)
    {
        builder.ToTable("meal_dishes", FoodSchema.Name);
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.HasAlternateKey(d => new { d.Id, d.HouseholdId });
        builder.Property(d => d.Name).HasMaxLength(MealDish.MaxNameLength).IsRequired();
        builder.Property(d => d.Ingredients).HasColumnType("jsonb").IsRequired()
            .HasConversion(
                list => JsonSerializer.Serialize(list, Json),
                json => JsonSerializer.Deserialize<List<MealIngredientSnapshot>>(json, Json) ?? new List<MealIngredientSnapshot>(),
                new ValueComparer<List<MealIngredientSnapshot>>(
                    (left, right) => left!.SequenceEqual(right!),
                    list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    list => list.ToList()));
        builder.Ignore(d => d.IsEdited);
        builder.HasOne<Household>().WithMany().HasForeignKey(d => d.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        // The recipe it was copied from; a library recipe is archived, not deleted.
        builder.HasOne<Recipe>().WithMany().HasForeignKey(d => new { d.RecipeId, d.HouseholdId })
            .HasPrincipalKey(r => new { r.Id, r.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.HouseholdId);
        builder.HasIndex(d => d.RecipeId);
    }
}
