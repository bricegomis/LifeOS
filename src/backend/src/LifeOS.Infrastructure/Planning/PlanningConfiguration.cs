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

internal sealed class PlannedSessionConfiguration : IEntityTypeConfiguration<PlannedSession>
{
    public void Configure(EntityTypeBuilder<PlannedSession> builder)
    {
        builder.ToTable("sessions", PlanningSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_planned_session_hours",
                "\"Start\" >= TIME '06:00' AND \"DurationMinutes\" >= 15 AND EXTRACT(EPOCH FROM \"Start\") / 60 + \"DurationMinutes\" <= 1260");
            t.HasCheckConstraint("ck_planned_session_decision",
                "(\"ProposalId\" IS NULL AND \"Decision\" IS NULL) OR " +
                "(\"ProposalId\" IS NOT NULL AND \"Decision\" IN ('pending', 'accepted', 'refused', 'expired'))");
            t.HasCheckConstraint("ck_planned_session_content", "NOT (\"TemplateId\" IS NOT NULL AND \"RoutineId\" IS NOT NULL)");
            t.HasCheckConstraint("ck_planned_session_outcome",
                "\"Outcome\" IS NULL OR \"Outcome\" IN ('done', 'notdone')");
            t.HasCheckConstraint("ck_planned_session_remind",
                "\"RemindMinutesBefore\" IS NULL OR \"RemindMinutesBefore\" IN (0, 15, 60)");
            t.HasCheckConstraint("ck_planned_session_distance",
                "\"DistanceKm\" IS NULL OR (\"DistanceKm\" >= 0 AND \"DistanceKm\" <= 1000)");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Sport).HasMaxLength(20).IsRequired();
        builder.Property(s => s.TemplateName).HasMaxLength(PlannedSession.MaxNameLength);
        builder.Property(s => s.RoutineName).HasMaxLength(PlannedSession.MaxNameLength);
        builder.Property(s => s.DistanceKm).HasPrecision(7, 2);
        builder.Property(s => s.Note).HasMaxLength(PlannedSession.MaxNoteLength);
        builder.Property(s => s.Decision).HasMaxLength(10);
        builder.Property(s => s.RefuseReason).HasMaxLength(PlannedSession.MaxReasonLength);
        builder.Property(s => s.Outcome).HasMaxLength(10);
        builder.Property(s => s.OutcomeReason).HasMaxLength(PlannedSession.MaxReasonLength);
        builder.Ignore(s => s.End);
        builder.Ignore(s => s.IsInPlan);
        builder.Ignore(s => s.IsMatchable);
        // Template, routine and done session are the Sport module's: plain ids, no foreign key across modules (ADR 0009).
        builder.HasOne<Household>().WithMany().HasForeignKey(s => s.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(s => new { s.MemberProfileId, s.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MealProposal>().WithMany().HasForeignKey(s => new { s.ProposalId, s.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.HouseholdId, s.Date });
        builder.HasIndex(s => s.ProposalId);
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

internal sealed class WorkdayConfiguration : IEntityTypeConfiguration<Workday>
{
    public void Configure(EntityTypeBuilder<Workday> builder)
    {
        builder.ToTable("workdays", PlanningSchema.Name, t =>
            t.HasCheckConstraint("ck_workday_status", "\"Status\" IN ('office', 'remote', 'travel', 'off')"));
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.Property(w => w.Status).HasMaxLength(10).IsRequired();
        builder.Property(w => w.Note).HasMaxLength(Workday.MaxNoteLength);
        builder.HasOne<Household>().WithMany().HasForeignKey(w => w.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(w => new { w.MemberProfileId, w.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(w => new { w.HouseholdId, w.MemberProfileId, w.Date }).IsUnique();
    }
}

internal sealed class WeekReviewConfiguration : IEntityTypeConfiguration<WeekReview>
{
    public void Configure(EntityTypeBuilder<WeekReview> builder)
    {
        builder.ToTable("week_reviews", PlanningSchema.Name);
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Note).HasMaxLength(WeekReview.MaxNoteLength).IsRequired();
        builder.Property(r => r.Comment).HasMaxLength(WeekReview.MaxCommentLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => new { r.HouseholdId, r.OwnerUserId, r.Monday }).IsUnique();
    }
}

internal sealed class CalendarFeedConfiguration : IEntityTypeConfiguration<CalendarFeed>
{
    public void Configure(EntityTypeBuilder<CalendarFeed> builder)
    {
        builder.ToTable("calendar_feeds", PlanningSchema.Name);
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.Token).HasMaxLength(CalendarFeed.TokenLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(f => f.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(f => f.HouseholdId).IsUnique();
        builder.HasIndex(f => f.Token).IsUnique();
    }
}

internal sealed class OutlookConnectionConfiguration : IEntityTypeConfiguration<OutlookConnection>
{
    public void Configure(EntityTypeBuilder<OutlookConnection> builder)
    {
        builder.ToTable("outlook_connections", PlanningSchema.Name);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Account).HasMaxLength(OutlookConnection.AccountMaxLength);
        builder.Property(c => c.CalendarId).HasMaxLength(OutlookEvent.EventIdMaxLength);
        builder.Property(c => c.CalendarName).HasMaxLength(OutlookConnection.CalendarNameMaxLength);
        builder.Property(c => c.LastError).HasMaxLength(OutlookConnection.ErrorMaxLength);
        builder.Property(c => c.SignInUserCode).HasMaxLength(40);
        builder.Property(c => c.SignInUri).HasMaxLength(200);
        builder.HasOne<Household>().WithMany().HasForeignKey(c => c.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.HouseholdId).IsUnique();
    }
}

internal sealed class OutlookEventConfiguration : IEntityTypeConfiguration<OutlookEvent>
{
    public void Configure(EntityTypeBuilder<OutlookEvent> builder)
    {
        builder.ToTable("outlook_events", PlanningSchema.Name);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Key).HasMaxLength(OutlookEvent.KeyMaxLength).IsRequired();
        builder.Property(e => e.EventId).HasMaxLength(OutlookEvent.EventIdMaxLength).IsRequired();
        builder.Property(e => e.Fingerprint).HasMaxLength(OutlookEvent.FingerprintLength).IsRequired();
        builder.HasOne<Household>().WithMany().HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.HouseholdId, e.Key }).IsUnique();
    }
}
