using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class ExerciseFavoriteConfiguration : IEntityTypeConfiguration<ExerciseFavorite>
{
    public void Configure(EntityTypeBuilder<ExerciseFavorite> builder)
    {
        builder.ToTable("exercise_favorites", SportsSchema.Name);
        builder.HasKey(f => new { f.HouseholdId, f.ExerciseId });
        builder.HasOne<Household>().WithMany().HasForeignKey(f => f.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(f => f.ExerciseId).OnDelete(DeleteBehavior.Cascade);
    }
}
