using LifeOS.Domain.Games;
using LifeOS.Domain.Households;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LifeOS.Infrastructure.Games;

internal sealed class BoardGameConfiguration : IEntityTypeConfiguration<BoardGame>
{
    public void Configure(EntityTypeBuilder<BoardGame> builder)
    {
        builder.ToTable("games", GamesSchema.Name, t =>
        {
            t.HasCheckConstraint("ck_board_game_state", "\"State\" IN ('suggested', 'home', 'wanted', 'gone', 'notwanted')");
            t.HasCheckConstraint("ck_board_game_players",
                "(\"MinPlayers\" IS NULL OR \"MinPlayers\" >= 1) AND (\"MaxPlayers\" IS NULL OR \"MaxPlayers\" >= 1) " +
                "AND (\"MinPlayers\" IS NULL OR \"MaxPlayers\" IS NULL OR \"MinPlayers\" <= \"MaxPlayers\")");
            t.HasCheckConstraint("ck_board_game_minutes",
                "(\"MinMinutes\" IS NULL OR \"MinMinutes\" >= 1) AND (\"MaxMinutes\" IS NULL OR \"MaxMinutes\" >= 1) " +
                "AND (\"MinMinutes\" IS NULL OR \"MaxMinutes\" IS NULL OR \"MinMinutes\" <= \"MaxMinutes\")");
            t.HasCheckConstraint("ck_board_game_suggestion", "(\"State\" = 'suggested') = (\"SuggestedOn\" IS NOT NULL)");
            t.HasCheckConstraint("ck_board_game_not_self_extension", "\"BaseGameId\" IS NULL OR \"BaseGameId\" <> \"Id\"");
            t.HasCheckConstraint("ck_board_game_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
            t.HasCheckConstraint("ck_board_game_bgg_rating", "\"BggRating\" IS NULL OR \"BggRating\" BETWEEN 0 AND 10");
        });
        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.HasAlternateKey(g => new { g.Id, g.HouseholdId });
        builder.Property(g => g.Name).HasMaxLength(BoardGame.MaxNameLength).IsRequired();
        builder.Property(g => g.Authors).HasMaxLength(BoardGame.MaxPeopleLength);
        builder.Property(g => g.Publisher).HasMaxLength(BoardGame.MaxPeopleLength);
        builder.Property(g => g.Categories).HasColumnName("categories").IsRequired();
        builder.Property(g => g.Description).HasMaxLength(BoardGame.MaxDescriptionLength);
        builder.Property(g => g.Notes).HasMaxLength(BoardGame.MaxNotesLength);
        builder.Property(g => g.State).HasMaxLength(10).IsRequired();
        builder.Property(g => g.GoneReason).HasMaxLength(BoardGame.MaxReasonLength);
        builder.Property(g => g.NotWantedReason).HasMaxLength(BoardGame.MaxReasonLength);
        builder.Property(g => g.SuggestionReason).HasMaxLength(BoardGame.MaxSuggestionLength);
        builder.Property(g => g.ImagePath).HasMaxLength(500);
        builder.Property(g => g.ImageContentType).HasMaxLength(100);
        builder.Property(g => g.BggRating).HasPrecision(3, 1);
        builder.Ignore(g => g.IsExtension);
        builder.Ignore(g => g.HasImage);
        builder.Ignore(g => g.Mean);
        builder.HasOne<Household>().WithMany().HasForeignKey(g => g.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        // An extension's base game is in the same household; the library deletes the extensions with their base game.
        builder.HasOne<BoardGame>().WithMany().HasForeignKey(g => new { g.BaseGameId, g.HouseholdId })
            .HasPrincipalKey(g => new { g.Id, g.HouseholdId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(g => new { g.HouseholdId, g.Name });
        builder.HasIndex(g => g.BggCheckedAt);

        builder.OwnsMany(g => g.Ratings, ratings =>
        {
            ratings.ToTable("ratings", GamesSchema.Name, t =>
            {
                t.HasCheckConstraint("ck_board_game_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                t.HasCheckConstraint("ck_board_game_rating_given", "\"Rating\" IS NOT NULL OR \"Comment\" IS NOT NULL");
            });
            ratings.WithOwner().HasForeignKey("GameId");
            ratings.HasKey(r => r.Id);
            ratings.Property(r => r.Id).ValueGeneratedNever();
            ratings.Property(r => r.Comment).HasMaxLength(BoardGame.MaxCommentLength);
            ratings.HasIndex("GameId", nameof(GameRating.MemberProfileId)).IsUnique();
            // A rating belongs to a profile of the game's household; deleting the profile deletes its ratings.
            ratings.HasOne<MemberProfile>().WithMany().HasForeignKey(r => new { r.MemberProfileId, r.HouseholdId })
                .HasPrincipalKey(p => new { p.Id, p.HouseholdId }).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Navigation(g => g.Ratings).HasField("_ratings").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
