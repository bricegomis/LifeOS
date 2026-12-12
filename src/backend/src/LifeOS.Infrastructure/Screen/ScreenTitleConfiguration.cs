using LifeOS.Domain.Households;
using LifeOS.Domain.Screen;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Screen;

internal sealed class ScreenTitleConfiguration : IEntityTypeConfiguration<ScreenTitle>
{
    public void Configure(EntityTypeBuilder<ScreenTitle> builder)
    {
        builder.ToTable("titles", ScreenSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_screen_title_kind", "\"Kind\" IN ('film', 'series')");
            t.HasCheckConstraint("ck_screen_title_production",
                "(\"Kind\" = 'film' AND \"Production\" IS NULL) OR (\"Kind\" = 'series' AND \"Production\" IN ('running', 'ended', 'cancelled'))");
            t.HasCheckConstraint("ck_screen_title_duration", "\"DurationMinutes\" IS NULL OR (\"Kind\" = 'film' AND \"DurationMinutes\" > 0)");
            t.HasCheckConstraint("ck_screen_title_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
            t.HasCheckConstraint("ck_screen_title_public_ratings",
                "(\"TmdbRating\" IS NULL OR \"TmdbRating\" BETWEEN 0 AND 10) AND (\"ImdbRating\" IS NULL OR \"ImdbRating\" BETWEEN 0 AND 10) " +
                "AND (\"RottenTomatoes\" IS NULL OR \"RottenTomatoes\" BETWEEN 0 AND 100) AND (\"Metacritic\" IS NULL OR \"Metacritic\" BETWEEN 0 AND 100)");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.HasAlternateKey(t => new { t.Id, t.HouseholdId });
        builder.Property(t => t.Kind).HasMaxLength(10).IsRequired();
        builder.Property(t => t.Title).HasMaxLength(ScreenTitle.MaxTitleLength).IsRequired();
        builder.Property(t => t.Production).HasMaxLength(10);
        builder.Property(t => t.Genres).HasColumnName("genres").IsRequired();
        builder.Property(t => t.Notes).HasMaxLength(ScreenTitle.MaxNotesLength);
        builder.Property(t => t.Summary).HasMaxLength(ScreenTitle.MaxSummaryLength);
        builder.Property(t => t.NotWantedReason).HasMaxLength(ScreenTitle.MaxReasonLength);
        builder.Property(t => t.SuggestionReason).HasMaxLength(ScreenTitle.MaxSuggestionLength);
        builder.Property(t => t.SuggestedFor).HasColumnName("suggested_for").IsRequired();
        builder.Property(t => t.ImagePath).HasMaxLength(500);
        builder.Property(t => t.ImageContentType).HasMaxLength(100);
        builder.Property(t => t.ImdbId).HasMaxLength(20);
        builder.Property(t => t.TmdbRating).HasPrecision(3, 1);
        builder.Property(t => t.ImdbRating).HasPrecision(3, 1);
        builder.Ignore(t => t.IsSeries);
        builder.Ignore(t => t.HasImage);
        builder.Ignore(t => t.State);
        builder.Ignore(t => t.LastViewing);
        builder.Ignore(t => t.CurrentViewing);
        builder.Ignore(t => t.ShownViewing);
        builder.Ignore(t => t.NextEpisode);
        builder.Ignore(t => t.OrderedEpisodes);
        builder.Ignore(t => t.OrderedViewings);
        builder.HasOne<Household>().WithMany().HasForeignKey(t => t.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(t => new { t.HouseholdId, t.Title });
        builder.HasIndex(t => t.RatingsCheckedAt);

        builder.OwnsMany(t => t.Episodes, episodes =>
        {
            episodes.ToTable("episodes", ScreenSchema.Name, t =>
                t.HasCheckConstraint("ck_screen_episode_numbers", "\"Season\" >= 1 AND \"Number\" >= 1"));
            episodes.WithOwner().HasForeignKey("TitleId");
            episodes.HasKey(e => e.Id);
            episodes.Property(e => e.Id).ValueGeneratedNever();
            episodes.Property(e => e.Title).HasMaxLength(ScreenEpisode.MaxTitleLength);
            episodes.HasIndex("TitleId", nameof(ScreenEpisode.Season), nameof(ScreenEpisode.Number)).IsUnique();
        });
        builder.Navigation(t => t.Episodes).HasField("_episodes").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(t => t.Viewings, viewings =>
        {
            viewings.ToTable("viewings", ScreenSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_screen_viewing_outcome", "\"Outcome\" IN ('watching', 'watched', 'abandoned')");
                t.HasCheckConstraint("ck_screen_viewing_dates", "\"StartedOn\" IS NULL OR \"FinishedOn\" IS NULL OR \"FinishedOn\" >= \"StartedOn\"");
            });
            viewings.WithOwner().HasForeignKey("TitleId");
            viewings.HasKey(v => v.Id);
            viewings.Property(v => v.Id).ValueGeneratedNever();
            viewings.Property(v => v.Outcome).HasMaxLength(10).IsRequired();
            viewings.Property(v => v.AbandonReason).HasMaxLength(ScreenTitle.MaxReasonLength);
            viewings.HasIndex("TitleId", nameof(ScreenViewing.Position)).IsUnique();
            // One viewing in progress at a time per title.
            viewings.HasIndex("TitleId").IsUnique().HasFilter("\"Outcome\" = 'watching'").HasDatabaseName("ix_screen_viewings_one_in_progress");

            viewings.OwnsMany(v => v.Ticks, ticks =>
            {
                ticks.ToTable("episode_ticks", ScreenSchema.Name);
                ticks.WithOwner().HasForeignKey("ViewingId");
                ticks.HasKey(k => k.Id);
                ticks.Property(k => k.Id).ValueGeneratedNever();
                ticks.HasIndex("ViewingId", nameof(EpisodeTick.EpisodeId)).IsUnique();
            });
            viewings.Navigation(v => v.Ticks).HasField("_ticks").UsePropertyAccessMode(PropertyAccessMode.Field);

            viewings.OwnsMany(v => v.SeasonRatings, ratings =>
            {
                ratings.ToTable("season_ratings", ScreenSchema.Name, t =>
                    t.HasCheckConstraint("ck_screen_season_rating", "\"Rating\" >= 0 AND \"Rating\" <= 10"));
                ratings.WithOwner().HasForeignKey("ViewingId");
                ratings.HasKey(r => r.Id);
                ratings.Property(r => r.Id).ValueGeneratedNever();
                ratings.HasIndex("ViewingId", nameof(SeasonRating.Season)).IsUnique();
            });
            viewings.Navigation(v => v.SeasonRatings).HasField("_seasonRatings").UsePropertyAccessMode(PropertyAccessMode.Field);

            // Who saw the viewing, each with their own rating and review; a profile removed from the household leaves it.
            viewings.OwnsMany(v => v.Viewers, viewers =>
            {
                viewers.ToTable("viewers", ScreenSchema.Name, t =>
                    t.HasCheckConstraint("ck_screen_viewer_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)"));
                viewers.WithOwner().HasForeignKey("ViewingId");
                viewers.HasKey(r => r.Id);
                viewers.Property(r => r.Id).ValueGeneratedNever();
                viewers.Property(r => r.Review).HasMaxLength(ScreenViewing.MaxReviewLength);
                viewers.HasIndex("ViewingId", nameof(ScreenViewer.MemberProfileId)).IsUnique();
                viewers.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
                    .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
            });
            viewings.Navigation(v => v.Viewers).HasField("_viewers").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        builder.Navigation(t => t.Viewings).HasField("_viewings").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
