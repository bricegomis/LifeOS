using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class SportGuidelinesConfiguration : IEntityTypeConfiguration<SportGuidelines>
{
    public void Configure(EntityTypeBuilder<SportGuidelines> builder)
    {
        builder.ToTable("guidelines", SportsSchema.Name, t =>
            t.HasCheckConstraint("ck_sport_guidelines_updated_by", "\"UpdatedBy\" IN ('user', 'assistant')"));
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Text).HasMaxLength(SportGuidelines.MaxTextLength).IsRequired();
        builder.Property(g => g.UpdatedBy).HasMaxLength(20).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(g => g.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(g => new { g.MemberProfileId, g.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(g => new { g.HouseholdId, g.MemberProfileId }).IsUnique();
    }
}
