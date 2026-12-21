using LifeOS.Domain.Households;
using LifeOS.Domain.VideoGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.VideoGames;

internal sealed class VideoGameConfiguration : IEntityTypeConfiguration<VideoGame>
{
    public void Configure(EntityTypeBuilder<VideoGame> builder)
    {
        builder.ToTable("games", VideoGamesSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_video_game_state",
                "\"State\" IN ('suggested', 'wanted', 'toplay', 'playing', 'done', 'dropped', 'notwanted')");
            t.HasCheckConstraint("ck_video_game_players",
                "(\"MinPlayers\" IS NULL OR \"MinPlayers\" >= 1) AND (\"MaxPlayers\" IS NULL OR \"MaxPlayers\" >= 1) " +
                "AND (\"MinPlayers\" IS NULL OR \"MaxPlayers\" IS NULL OR \"MinPlayers\" <= \"MaxPlayers\")");
            t.HasCheckConstraint("ck_video_game_pegi", "\"Pegi\" IS NULL OR \"Pegi\" IN (3, 7, 12, 16, 18)");
            t.HasCheckConstraint("ck_video_game_progress", "\"Progress\" IS NULL OR \"Progress\" BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_video_game_hours", "\"HoursPlayed\" IS NULL OR \"HoursPlayed\" >= 0");
            t.HasCheckConstraint("ck_video_game_suggestion", "(\"State\" = 'suggested') = (\"SuggestedOn\" IS NOT NULL)");
            t.HasCheckConstraint("ck_video_game_igdb",
                "(\"IgdbRating\" IS NULL OR \"IgdbRating\" BETWEEN 0 AND 100) AND (\"IgdbCriticRating\" IS NULL OR \"IgdbCriticRating\" BETWEEN 0 AND 100)");
            t.HasCheckConstraint("ck_video_game_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
        });
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.HasAlternateKey(g => new { g.Id, g.HouseholdId });
        builder.Property(g => g.Title).HasMaxLength(VideoGame.MaxTitleLength).IsRequired();
        builder.Property(g => g.Developer).HasMaxLength(VideoGame.MaxPeopleLength);
        builder.Property(g => g.Publisher).HasMaxLength(VideoGame.MaxPeopleLength);
        builder.Property(g => g.PlatformCodes).HasColumnName("platforms").IsRequired();
        builder.Property(g => g.Genres).HasColumnName("genres").IsRequired();
        builder.Property(g => g.ModeCodes).HasColumnName("modes").IsRequired();
        builder.Property(g => g.FinishedOn).HasColumnName("finished_on").IsRequired();
        builder.Property(g => g.IgdbUrl).HasMaxLength(VideoGame.MaxPeopleLength);
        builder.HasIndex(g => g.IgdbCheckedAt);
        builder.Property(g => g.Description).HasMaxLength(VideoGame.MaxDescriptionLength);
        builder.Property(g => g.Notes).HasMaxLength(VideoGame.MaxNotesLength);
        builder.Property(g => g.State).HasMaxLength(10).IsRequired();
        builder.Property(g => g.DroppedReason).HasMaxLength(VideoGame.MaxReasonLength);
        builder.Property(g => g.NotWantedReason).HasMaxLength(VideoGame.MaxReasonLength);
        builder.Property(g => g.SuggestionReason).HasMaxLength(VideoGame.MaxSuggestionLength);
        builder.Property(g => g.HoursPlayed).HasPrecision(6, 1);
        builder.Property(g => g.ImagePath).HasMaxLength(500);
        builder.Property(g => g.ImageContentType).HasMaxLength(100);
        builder.Ignore(g => g.HasImage);
        builder.Ignore(g => g.IsOwned);
        builder.Ignore(g => g.IsMultiplayer);
        builder.Ignore(g => g.Mean);
        builder.HasOne<Household>().WithMany().HasForeignKey(g => g.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(g => new { g.HouseholdId, g.Title });

        builder.OwnsMany(g => g.Ratings, ratings =>
        {
            ratings.ToTable("ratings", VideoGamesSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_video_game_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                t.HasCheckConstraint("ck_video_game_rating_given", "\"Rating\" IS NOT NULL OR \"Comment\" IS NOT NULL");
            });
            ratings.WithOwner().HasForeignKey("GameId");
            ratings.HasKey(r => r.Id);
            ratings.Property(r => r.Id).ValueGeneratedNever();
            ratings.Property(r => r.Comment).HasMaxLength(VideoGame.MaxCommentLength);
            ratings.HasIndex("GameId", nameof(VideoGameRating.MemberProfileId)).IsUnique();
            // A rating belongs to a profile of the game's household; deleting the profile deletes its ratings.
            ratings.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
                .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Navigation(g => g.Ratings).HasField("_ratings").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
