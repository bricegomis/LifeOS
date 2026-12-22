using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class RunningStopReasonConfiguration : IEntityTypeConfiguration<RunningStopReason>
{
    public void Configure(EntityTypeBuilder<RunningStopReason> builder)
    {
        builder.ToTable("running_stop_reasons", SportsSchema.Name, t =>
            t.HasCheckConstraint("ck_sport_running_stop_reasons_reason", "\"Reason\" IN ('injury', 'illness', 'holiday', 'other')"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Reason).HasMaxLength(20).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.HouseholdId, r.MemberProfileId, r.LastRunOn }).IsUnique();
    }
}
