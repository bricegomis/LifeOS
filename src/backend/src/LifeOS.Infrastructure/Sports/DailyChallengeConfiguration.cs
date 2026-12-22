using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class DailyChallengeConfiguration : IEntityTypeConfiguration<DailyChallenge>
{
    public void Configure(EntityTypeBuilder<DailyChallenge> builder)
    {
        builder.ToTable("daily_challenges", SportsSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_daily_challenge_unit", "\"Unit\" IN ('reps', 'minutes')");
            t.HasCheckConstraint("ck_daily_challenge_period", "\"StoppedOn\" IS NULL OR \"StoppedOn\" >= \"StartedOn\"");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasAlternateKey(c => new { c.Id, c.HouseholdId });
        builder.Property(c => c.Name).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Unit).HasMaxLength(10).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(c => c.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(c => new { c.MemberProfileId, c.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.HouseholdId, c.MemberProfileId });
        builder.Ignore(c => c.LatestWeeklyTarget);
        builder.Property(c => c.WeeklyLevels).IsRequired();
        builder.OwnsMany(c => c.Rules, rules =>
        {
            rules.ToTable("daily_challenge_rules", SportsSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_challenge_rule_target", "\"DailyTarget\" > 0");
                t.HasCheckConstraint("ck_challenge_rule_jokers", "\"JokersPerWeek\" >= 0 AND \"JokersPerWeek\" <= 2");
            });
            rules.WithOwner().HasForeignKey("ChallengeId");
            rules.HasKey("ChallengeId", nameof(ChallengeRule.ValidFrom));
        });
        builder.OwnsMany(c => c.WeeklyTargets, targets =>
        {
            targets.ToTable("daily_challenge_weekly_targets", SportsSchema.Name, t =>
                t.HasCheckConstraint("ck_challenge_weekly_target", "\"Target\" > 0"));
            targets.WithOwner().HasForeignKey("ChallengeId");
            targets.HasKey("ChallengeId", nameof(ChallengeWeeklyTarget.ValidFrom));
        });
        builder.Navigation(c => c.WeeklyTargets).HasField("_weeklyTargets").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Rules).HasField("_rules").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ChallengePauseConfiguration : IEntityTypeConfiguration<ChallengePause>
{
    public void Configure(EntityTypeBuilder<ChallengePause> builder)
    {
        builder.ToTable("challenge_pauses", SportsSchema.Name, t =>
            t.HasCheckConstraint("ck_challenge_pause_period", "\"Until\" IS NULL OR \"Until\" >= \"From\""));
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasOne<Household>().WithMany().HasForeignKey(p => p.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(p => new { p.MemberProfileId, p.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.HouseholdId, p.MemberProfileId }).IsUnique().HasFilter("\"Until\" IS NULL");
    }
}

internal sealed class ChallengeEntryConfiguration : IEntityTypeConfiguration<ChallengeEntry>
{
    public void Configure(EntityTypeBuilder<ChallengeEntry> builder)
    {
        builder.ToTable("challenge_entries", SportsSchema.Name, t =>
            t.HasCheckConstraint("ck_challenge_entry_quantity", "\"Quantity\" > 0 AND \"Quantity\" <= 10000"));
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.HasOne<DailyChallenge>().WithMany().HasForeignKey(e => new { e.ChallengeId, e.HouseholdId })
            .HasPrincipalKey(c => new { c.Id, c.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.ChallengeId, e.Date });
    }
}
