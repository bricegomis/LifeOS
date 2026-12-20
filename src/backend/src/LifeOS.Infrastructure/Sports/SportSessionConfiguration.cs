using LifeOS.Domain.Households;
using LifeOS.Domain.Sports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Sports;

internal sealed class SportSessionConfiguration : IEntityTypeConfiguration<SportSession>
{
    public void Configure(EntityTypeBuilder<SportSession> builder)
    {
        builder.ToTable("sport_sessions", SportsSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_sport_session_sport", $"\"Sport\" IN ({SportsSchema.SportCodes})");
            t.HasCheckConstraint("ck_sport_session_duration", "\"DurationMinutes\" > 0 AND \"DurationMinutes\" <= 1440");
            t.HasCheckConstraint("ck_sport_session_values",
                "(\"Calories\" IS NULL OR \"Calories\" >= 0) AND (\"DistanceKm\" IS NULL OR \"DistanceKm\" >= 0)" +
                " AND (\"Effort\" IS NULL OR (\"Effort\" >= 1 AND \"Effort\" <= 10))" +
                " AND (\"Feel\" IS NULL OR \"Feel\" IN ('very_weak', 'weak', 'normal', 'strong', 'very_strong'))");
            t.HasCheckConstraint("ck_sport_session_source",
                "(\"Source\" = 'manual' AND \"GarminActivityId\" IS NULL) OR (\"Source\" = 'garmin' AND \"GarminActivityId\" IS NOT NULL)");
            t.HasCheckConstraint("ck_sport_session_times", "\"EndedAt\" > \"StartedAt\"");
        });
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Sport).HasMaxLength(30).IsRequired();
        builder.Property(s => s.DistanceKm).HasPrecision(8, 3);
        builder.Property(s => s.Notes).HasMaxLength(4000).IsRequired();
        builder.Property(s => s.Source).HasMaxLength(30).IsRequired();
        builder.Property(s => s.Feel).HasMaxLength(20);
        builder.Property(s => s.AverageSpeedKmh).HasPrecision(7, 2);
        builder.Property(s => s.AerobicTrainingEffect).HasPrecision(3, 1);
        builder.Property(s => s.AnaerobicTrainingEffect).HasPrecision(3, 1);
        builder.Property(s => s.GarminType).HasMaxLength(60);
        builder.Property(s => s.GarminName).HasMaxLength(200);
        builder.Property(s => s.GarminRaw).HasColumnType("jsonb");
        builder.HasOne<Household>().WithMany().HasForeignKey(s => s.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<MemberProfile>().WithMany().HasForeignKey(s => new { s.MemberProfileId, s.HouseholdId })
            .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SportTemplate>().WithMany().HasForeignKey(s => new { s.TemplateId, s.HouseholdId })
            .HasPrincipalKey(t => new { t.Id, t.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.HouseholdId, s.MemberProfileId, s.Date });
        builder.Ignore(s => s.OrderedPhotos);
        builder.Ignore(s => s.OrderedLoads);
        builder.OwnsMany(s => s.Photos, photos =>
        {
            photos.ToTable("sport_session_photos", SportsSchema.Name);
            photos.WithOwner().HasForeignKey("SessionId");
            photos.HasKey(p => p.Id);
            photos.Property(p => p.Id).ValueGeneratedNever();
            photos.Property(p => p.ImagePath).HasMaxLength(500).IsRequired();
            photos.Property(p => p.ImageContentType).HasMaxLength(100).IsRequired();
            photos.HasIndex("SessionId", nameof(SportSessionPhoto.Position));
        });
        builder.Navigation(s => s.Photos).HasField("_photos").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.OwnsMany(s => s.Loads, loads =>
        {
            loads.ToTable("sport_session_loads", SportsSchema.Name, t =>
                t.HasCheckConstraint("ck_sport_session_load_values",
                    "(\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 1000))" +
                    " AND (\"Sets\" IS NULL OR (\"Sets\" >= 1 AND \"Sets\" <= 50))" +
                    " AND (\"Reps\" IS NULL OR (\"Reps\" >= 1 AND \"Reps\" <= 1000))"));
            loads.WithOwner().HasForeignKey("SessionId");
            loads.HasKey(l => l.Id);
            loads.Property(l => l.Id).ValueGeneratedNever();
            loads.Property(l => l.LoadKg).HasPrecision(7, 2);
            loads.Property(l => l.Note).HasMaxLength(SportSessionLoad.MaxNoteLength);
            // An own or a shared exercise (no household on a shared one): the application checks it is visible to the household.
            // Exercises are archived, never deleted, except with their household.
            loads.HasOne<Exercise>().WithMany().HasForeignKey(l => l.ExerciseId).OnDelete(DeleteBehavior.NoAction);
            loads.HasIndex("SessionId", nameof(SportSessionLoad.Position));
            loads.HasIndex(l => l.ExerciseId);
        });
        builder.Navigation(s => s.Loads).HasField("_loads").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(s => s.OrderedWodMovements);
        builder.OwnsOne(s => s.Wod, wod =>
        {
            wod.ToTable("sport_session_wods", SportsSchema.Name, t =>
                t.HasCheckConstraint("ck_sport_session_wod_format", "\"Format\" IN ('fortime','amrap','emom','tabata','force','other')"));
            wod.WithOwner().HasForeignKey("SessionId");
            wod.Property(w => w.Name).HasMaxLength(SessionWod.MaxNameLength).IsRequired();
            wod.Property(w => w.Format).HasMaxLength(10).IsRequired();
            wod.Property(w => w.ScoreLoadKg).HasPrecision(7, 2);
            wod.Property(w => w.ScoreText).HasMaxLength(SessionWod.MaxTextLength);
            wod.Property(w => w.Note).HasMaxLength(SessionWod.MaxNoteLength);
            wod.HasIndex(w => w.Name);
        });
        builder.OwnsMany(s => s.WodMovements, movements =>
        {
            movements.ToTable("sport_session_wod_movements", SportsSchema.Name, t =>
                t.HasCheckConstraint("ck_sport_session_wod_movement_load", "\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 1000)"));
            movements.WithOwner().HasForeignKey("SessionId");
            movements.HasKey(m => m.Id);
            movements.Property(m => m.Id).ValueGeneratedNever();
            movements.Property(m => m.Reps).HasMaxLength(WodMovement.MaxRepsLength);
            movements.Property(m => m.LoadKg).HasPrecision(7, 2);
            // An own or a shared exercise: the application checks it is visible to the household.
            movements.HasOne<Exercise>().WithMany().HasForeignKey(m => m.ExerciseId).OnDelete(DeleteBehavior.NoAction);
            movements.HasIndex("SessionId", nameof(WodMovement.Position));
            movements.HasIndex(m => m.ExerciseId);
        });
        builder.Navigation(s => s.WodMovements).HasField("_wodMovements").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.OwnsOne(s => s.Aftermath, aftermath =>
        {
            aftermath.ToTable("sport_session_aftermaths", SportsSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_sport_session_aftermath_values",
                    "\"MaxIntensity\" >= 1 AND \"MaxIntensity\" <= 10 AND \"Days\" >= 1 AND \"Days\" <= " + SessionAftermath.MaxDays);
                t.HasCheckConstraint("ck_sport_session_aftermath_zones", "cardinality(\"Zones\") > 0");
            });
            aftermath.WithOwner().HasForeignKey("SessionId");
            aftermath.Property(a => a.Zones).IsRequired();
            aftermath.Property(a => a.Note).HasMaxLength(SessionAftermath.MaxNoteLength);
        });
        builder.HasIndex(s => new { s.HouseholdId, s.MemberProfileId, s.GarminActivityId }).IsUnique()
            .HasFilter("\"GarminActivityId\" IS NOT NULL");
    }
}
