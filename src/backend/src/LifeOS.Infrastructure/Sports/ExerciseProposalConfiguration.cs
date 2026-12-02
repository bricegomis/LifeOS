using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

/// <summary>Proposals of the assistant (ADR 0028), deleted once accepted or refused, and with their routine.</summary>
internal sealed class ExerciseProposalConfiguration : IEntityTypeConfiguration<ExerciseProposal>
{
    public void Configure(EntityTypeBuilder<ExerciseProposal> builder)
    {
        builder.ToTable("exercise_proposals", SportsSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_exercise_proposal_target", "(\"RoutineId\" IS NULL) <> (\"RoutineName\" IS NULL)");
            t.HasCheckConstraint("ck_exercise_proposal_moment", "\"Moment\" IS NULL OR \"Moment\" IN ('matin', 'midi', 'soir')");
        });
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Title).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(p => p.Warning).HasMaxLength(500);
        builder.Property(p => p.RoutineName).HasMaxLength(100);
        builder.Property(p => p.Moment).HasMaxLength(10);
        builder.HasOne<Household>().WithMany().HasForeignKey(p => p.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(p => new { p.MemberProfileId, p.HouseholdId })
            .HasPrincipalKey(m => new { m.Id, m.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Routine>().WithMany().HasForeignKey(p => new { p.RoutineId, p.HouseholdId })
            .HasPrincipalKey(r => new { r.Id, r.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.HouseholdId);
        builder.OwnsMany(p => p.Lines, lines =>
        {
            lines.ToTable("exercise_proposal_lines", SportsSchema.Name, t =>
                t.HasCheckConstraint("ck_exercise_proposal_line_source", "(\"ExerciseId\" IS NULL) <> (\"CatalogId\" IS NULL)"));
            lines.WithOwner().HasForeignKey("ProposalId");
            lines.HasKey("ProposalId", nameof(ExerciseProposalLine.Position));
            lines.Property(l => l.Position).ValueGeneratedNever();
            lines.Property(l => l.CatalogId).HasMaxLength(100);
            lines.Property(l => l.LoadKg).HasPrecision(5, 1);
            lines.Property(l => l.Why).HasMaxLength(300);
            lines.HasOne<Exercise>().WithMany().HasForeignKey(l => new { l.ExerciseId, l.HouseholdId })
                .HasPrincipalKey(e => new { e.Id, e.HouseholdId }).OnDelete(DeleteBehavior.NoAction);
        });
        builder.Navigation(p => p.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(p => p.OrderedLines);
    }
}
