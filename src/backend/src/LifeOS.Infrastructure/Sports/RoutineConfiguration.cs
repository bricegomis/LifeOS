using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    public void Configure(EntityTypeBuilder<Exercise> builder)
    {
        builder.ToTable("exercises", SportsSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_exercise_measure", "\"Measure\" IN ('hold', 'reps')");
            t.HasCheckConstraint("ck_exercise_default_load", "\"DefaultLoadKg\" IS NULL OR (\"DefaultLoadKg\" > 0 AND \"DefaultLoadKg\" <= 500)");
            // Built from the catalogue so a new kind cannot be accepted by the domain and refused by the database.
            t.HasCheckConstraint("ck_exercise_kind", "\"Kind\" IS NULL OR \"Kind\" IN (" + string.Join(", ", ExerciseCatalog.Kinds.Keys.Select(k => $"'{k}'")) + ")");
            t.HasCheckConstraint("ck_exercise_level", "\"Level\" IS NULL OR \"Level\" IN ('beginner', 'intermediate', 'advanced')");
            t.HasCheckConstraint("ck_exercise_where", "\"AtHome\" OR \"AtGym\"");
            t.HasCheckConstraint("ck_exercise_shared", "(\"HouseholdId\" IS NULL) = (\"CatalogId\" IS NOT NULL)");
            t.HasCheckConstraint("ck_exercise_variants", "\"EasierExerciseId\" IS NULL OR \"HarderExerciseId\" IS NULL OR \"EasierExerciseId\" <> \"HarderExerciseId\"");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Instructions).HasMaxLength(Exercise.MaxInstructionsLength);
        builder.Property(e => e.Measure).HasMaxLength(10).IsRequired();
        builder.Property(e => e.DefaultLoadKg).HasPrecision(5, 1);
        builder.Property(e => e.Kind).HasMaxLength(20);
        builder.Property(e => e.Contraction).HasMaxLength(30);
        builder.Property(e => e.Level).HasMaxLength(20);
        builder.Property(e => e.AtHome).HasDefaultValue(true);
        builder.Property(e => e.Equipment).HasDefaultValueSql("'{}'::text[]");
        builder.Property(e => e.PrimaryMuscles).HasDefaultValueSql("'{}'::text[]");
        builder.Property(e => e.SecondaryMuscles).HasDefaultValueSql("'{}'::text[]");
        builder.Property(e => e.Indications).HasMaxLength(Exercise.MaxNotesLength);
        builder.Property(e => e.Precautions).HasMaxLength(Exercise.MaxNotesLength);
        builder.Property(e => e.HomeAlternative).HasMaxLength(500);
        builder.Property(e => e.VideoUrl).HasMaxLength(500);
        builder.Property(e => e.Aliases).HasDefaultValueSql("'{}'::text[]");
        builder.Property(e => e.RxStandard).HasMaxLength(500);
        builder.Property(e => e.Scaling).HasMaxLength(500);
        builder.Property(e => e.CatalogId).HasMaxLength(100);
        builder.Ignore(e => e.HasImage);
        builder.Ignore(e => e.IsShared);
        builder.Ignore(e => e.Thumbnail);
        builder.Ignore(e => e.OrderedPhotos);
        builder.HasOne<Household>().WithMany().HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        // A variant is an exercise the household sees (its own or a shared one), checked by the application: a shared
        // exercise has no household, so no composite key can tie it. Exercises are archived, never deleted, except with
        // their household.
        builder.HasOne<Exercise>().WithMany().HasForeignKey(e => e.EasierExerciseId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Exercise>().WithMany().HasForeignKey(e => e.HarderExerciseId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(e => e.HouseholdId);
        builder.HasIndex(e => e.CatalogId).IsUnique();
        builder.OwnsMany(e => e.Photos, photos =>
        {
            photos.ToTable("exercise_photos", SportsSchema.Name);
            photos.WithOwner().HasForeignKey("ExerciseId");
            photos.HasKey(p => p.Id);
            photos.Property(p => p.Id).ValueGeneratedNever();
            photos.Property(p => p.ImagePath).HasMaxLength(500).IsRequired();
            photos.Property(p => p.ImageContentType).HasMaxLength(100).IsRequired();
            photos.Property(p => p.Caption).HasMaxLength(60);
            photos.HasIndex("ExerciseId", nameof(ExercisePhoto.Position));
        });
        builder.Navigation(e => e.Photos).HasField("_photos").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class RoutineConfiguration : IEntityTypeConfiguration<Routine>
{
    public void Configure(EntityTypeBuilder<Routine> builder)
    {
        builder.ToTable("routines", SportsSchema.Name, t =>
            t.HasCheckConstraint("ck_routine_moment", "\"Moment\" IS NULL OR \"Moment\" IN ('matin', 'midi', 'soir')"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasAlternateKey(r => new { r.Id, r.HouseholdId });
        builder.Property(r => r.Name).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Moment).HasMaxLength(10);
        builder.HasOne<Household>().WithMany().HasForeignKey(r => r.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.HouseholdId, r.MemberProfileId });
        builder.OwnsMany(r => r.Versions, versions =>
        {
            versions.ToTable("routine_versions", SportsSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_routine_version_days", "\"Days\" >= 1 AND \"Days\" <= 127");
                t.HasCheckConstraint("ck_routine_version_jokers", "\"JokersPerWeek\" >= 0 AND \"JokersPerWeek\" <= 2");
            });
            versions.WithOwner().HasForeignKey("RoutineId");
            versions.HasKey("RoutineId", nameof(RoutineVersion.ValidFrom));
            versions.Ignore(v => v.OrderedLines);
            versions.OwnsMany(v => v.Lines, lines =>
            {
                lines.ToTable("routine_lines", SportsSchema.Name, t =>
                {
                    t.HasCheckConstraint("ck_routine_line_sets", "\"Sets\" >= 1 AND \"Sets\" <= 20");
                    t.HasCheckConstraint("ck_routine_line_target", "\"Target\" >= 1 AND \"Target\" <= 10000");
                    t.HasCheckConstraint("ck_routine_line_load", "\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 500)");
                });
                lines.WithOwner().HasForeignKey("RoutineId", "ValidFrom");
                lines.HasKey("RoutineId", "ValidFrom", nameof(RoutineLine.ExerciseId));
                lines.Property(l => l.LoadKg).HasPrecision(5, 1);
                // The household's own exercise or a shared one, checked by the application (RoutineLine.Create).
                lines.HasOne<Exercise>().WithMany().HasForeignKey(l => l.ExerciseId).OnDelete(DeleteBehavior.Restrict);
            });
            versions.Navigation(v => v.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        builder.Navigation(r => r.Versions).HasField("_versions").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class RoutineSessionConfiguration : IEntityTypeConfiguration<RoutineSession>
{
    public void Configure(EntityTypeBuilder<RoutineSession> builder)
    {
        builder.ToTable("routine_sessions", SportsSchema.Name);
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasAlternateKey(s => new { s.Id, s.HouseholdId });
        builder.Property(s => s.Comment).HasMaxLength(RoutineSession.MaxCommentLength);
        builder.HasOne<Routine>().WithMany().HasForeignKey(s => new { s.RoutineId, s.HouseholdId })
            .HasPrincipalKey(r => new { r.Id, r.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.RoutineId, s.Date });
    }
}

internal sealed class ExerciseCompletionConfiguration : IEntityTypeConfiguration<ExerciseCompletion>
{
    public void Configure(EntityTypeBuilder<ExerciseCompletion> builder)
    {
        builder.ToTable("exercise_completions", SportsSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_exercise_completion_value", "\"Value\" >= 1 AND \"Value\" <= 10000");
            t.HasCheckConstraint("ck_exercise_completion_load", "\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 500)");
            t.HasCheckConstraint("ck_exercise_completion_sets", "\"SetsDone\" >= 1 AND \"SetsDone\" <= 20");
            t.HasCheckConstraint("ck_exercise_completion_pass", "(\"RoutineId\" IS NULL) = (\"SessionId\" IS NULL)");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.LoadKg).HasPrecision(5, 1);
        builder.Ignore(c => c.InRoutine);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(c => new { c.MemberProfileId, c.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Routine>().WithMany().HasForeignKey(c => new { c.RoutineId, c.HouseholdId })
            .HasPrincipalKey(r => new { r.Id, r.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<RoutineSession>().WithMany().HasForeignKey(c => new { c.SessionId, c.HouseholdId })
            .HasPrincipalKey(s => new { s.Id, s.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        // The household's own exercise or a shared one, checked by the application.
        builder.HasOne<Exercise>().WithMany().HasForeignKey(c => c.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.SessionId, c.ExerciseId }).IsUnique();
        builder.HasIndex(c => new { c.RoutineId, c.Date });
        builder.HasIndex(c => new { c.HouseholdId, c.ExerciseId });
        builder.HasIndex(c => new { c.MemberProfileId, c.ExerciseId });
    }
}
