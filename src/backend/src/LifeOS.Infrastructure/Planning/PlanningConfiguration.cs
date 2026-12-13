using LifeOS.Domain.Households;
using LifeOS.Domain.Planning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Planning;

internal sealed class PlannedMealConfiguration : IEntityTypeConfiguration<PlannedMeal>
{
    public void Configure(EntityTypeBuilder<PlannedMeal> builder)
    {
        // At most one meal in the plan per day and moment: a deferrable exclusion constraint added by the migration
        // (ex_planned_meal_moment), so a swap of two meals is saved in one go.
        builder.ToTable("meals", PlanningSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_planned_meal_moment", "\"Moment\" IN ('breakfast', 'lunch', 'dinner')");
            t.HasCheckConstraint("ck_planned_meal_place", "\"Place\" IN ('home', 'work', 'away')");
            t.HasCheckConstraint("ck_planned_meal_hours",
                "\"Start\" >= TIME '06:00' AND \"DurationMinutes\" >= 15 AND EXTRACT(EPOCH FROM \"Start\") / 60 + \"DurationMinutes\" <= 1260");
            t.HasCheckConstraint("ck_planned_meal_decision",
                "(\"ProposalId\" IS NULL AND \"Decision\" IS NULL) OR " +
                "(\"ProposalId\" IS NOT NULL AND \"Decision\" IN ('pending', 'accepted', 'refused', 'expired'))");
            t.HasCheckConstraint("ck_planned_meal_content", "NOT (\"Nothing\" AND \"ContentId\" IS NOT NULL)");
        });
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Moment).HasMaxLength(10).IsRequired();
        builder.Property(m => m.Place).HasMaxLength(10).IsRequired();
        builder.Property(m => m.ProfileIds).IsRequired();
        builder.Property(m => m.NothingNote).HasMaxLength(PlannedMeal.MaxNothingNoteLength);
        builder.Property(m => m.Note).HasMaxLength(PlannedMeal.MaxNoteLength);
        builder.Property(m => m.Decision).HasMaxLength(10);
        builder.Property(m => m.RefuseReason).HasMaxLength(PlannedMeal.MaxReasonLength);
        builder.Ignore(m => m.End);
        builder.Ignore(m => m.IsInPlan);
        builder.HasOne<Household>().WithMany().HasForeignKey(m => m.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MealProposal>().WithMany().HasForeignKey(m => new { m.ProposalId, m.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.HouseholdId, m.Date });
        builder.HasIndex(m => m.ProposalId);
    }
}

internal sealed class MealProposalConfiguration : IEntityTypeConfiguration<MealProposal>
{
    public void Configure(EntityTypeBuilder<MealProposal> builder)
    {
        builder.ToTable("proposals", PlanningSchema.Name);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasAlternateKey(p => new { p.Id, p.HouseholdId });
        builder.Property(p => p.Explanation).HasMaxLength(MealProposal.MaxExplanationLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(p => p.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.HouseholdId, p.CreatedAt });
    }
}

internal sealed class PlannerRulesConfiguration : IEntityTypeConfiguration<PlannerRules>
{
    public void Configure(EntityTypeBuilder<PlannerRules> builder)
    {
        builder.ToTable("planner_rules", PlanningSchema.Name);
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Text).HasMaxLength(PlannerRules.MaxTextLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.HouseholdId).IsUnique();
    }
}
