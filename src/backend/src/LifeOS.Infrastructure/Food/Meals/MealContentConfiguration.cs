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
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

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
                    "(\"Kind\" = 'recipe' AND \"RecipeId\" IS NOT NULL AND \"FoodItemId\" IS NULL) OR " +
                    "(\"Kind\" = 'food' AND \"FoodItemId\" IS NOT NULL AND \"RecipeId\" IS NULL) OR " +
                    "(\"Kind\" = 'text' AND \"Text\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL) OR " +
                    "(\"Kind\" = 'choose' AND \"Role\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL)");
            });
            elements.WithOwner().HasForeignKey("ContentId");
            elements.HasKey(e => e.Id);
            elements.Property(e => e.Id).ValueGeneratedNever();
            elements.Property(e => e.Kind).HasMaxLength(10).IsRequired();
            elements.Property(e => e.Role).HasMaxLength(20);
            elements.Property(e => e.Text).HasMaxLength(MealElement.MaxTextLength);
            elements.Property(e => e.ReadyNote).HasMaxLength(MealElement.MaxReadyNoteLength);
            elements.Property(e => e.Quantity).HasPrecision(16, 6);
            elements.Property(e => e.Unit).HasMaxLength(10);
            elements.Property(e => e.EstimatedCost).HasPrecision(8, 2);
            elements.Property(e => e.EstimateNote).HasMaxLength(MealElement.MaxEstimateNoteLength);
            elements.Property(e => e.SnapshotName).HasMaxLength(300);
            elements.Property(e => e.SnapshotIngredients).HasColumnType("jsonb").IsRequired()
                .HasConversion(
                    list => JsonSerializer.Serialize(list, Json),
                    json => JsonSerializer.Deserialize<List<MealIngredientSnapshot>>(json, Json) ?? new List<MealIngredientSnapshot>(),
                    new ValueComparer<List<MealIngredientSnapshot>>(
                        (left, right) => left!.SequenceEqual(right!),
                        list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                        list => list.ToList()));
            // Real links to the household's library, never matched by name; a planned recipe or food is archived, not deleted.
            elements.HasOne<Recipe>().WithMany().HasForeignKey(e => new { e.RecipeId, e.HouseholdId })
                .HasPrincipalKey(r => new { r.Id, r.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
            elements.HasOne<FoodItem>().WithMany().HasForeignKey(e => new { e.FoodItemId, e.HouseholdId })
                .HasPrincipalKey(f => new { f.Id, f.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
            elements.HasIndex(e => e.RecipeId);
            elements.HasIndex(e => e.FoodItemId);
        });
        builder.Navigation(c => c.Elements).HasField("_elements").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
