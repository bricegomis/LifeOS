using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScreenModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "screen");

            migrationBuilder.CreateTable(
                name: "titles",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    Production = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    genres = table.Column<List<string>>(type: "text[]", nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    NotWanted = table.Column<bool>(type: "boolean", nullable: false),
                    NotWantedReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SuggestedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestionReason = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    ImagePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_titles", x => x.Id);
                    table.UniqueConstraint("AK_titles_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.CheckConstraint("ck_screen_title_duration", "\"DurationMinutes\" IS NULL OR (\"Kind\" = 'film' AND \"DurationMinutes\" > 0)");
                    table.CheckConstraint("ck_screen_title_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
                    table.CheckConstraint("ck_screen_title_kind", "\"Kind\" IN ('film', 'series')");
                    table.CheckConstraint("ck_screen_title_production", "(\"Kind\" = 'film' AND \"Production\" IS NULL) OR (\"Kind\" = 'series' AND \"Production\" IN ('running', 'ended', 'cancelled'))");
                    table.ForeignKey(
                        name: "FK_titles_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_titles_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "episodes",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Season = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AiredOn = table.Column<DateOnly>(type: "date", nullable: true),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_episodes", x => x.Id);
                    table.CheckConstraint("ck_screen_episode_numbers", "\"Season\" >= 1 AND \"Number\" >= 1");
                    table.ForeignKey(
                        name: "FK_episodes_titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "screen",
                        principalTable: "titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "viewings",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    StartedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    FinishedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Review = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AbandonReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    TitleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_viewings", x => x.Id);
                    table.CheckConstraint("ck_screen_viewing_dates", "\"StartedOn\" IS NULL OR \"FinishedOn\" IS NULL OR \"FinishedOn\" >= \"StartedOn\"");
                    table.CheckConstraint("ck_screen_viewing_outcome", "\"Outcome\" IN ('watching', 'watched', 'abandoned')");
                    table.CheckConstraint("ck_screen_viewing_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                    table.ForeignKey(
                        name: "FK_viewings_titles_TitleId",
                        column: x => x.TitleId,
                        principalSchema: "screen",
                        principalTable: "titles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "episode_ticks",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EpisodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    WatchedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    ViewingId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_episode_ticks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_episode_ticks_viewings_ViewingId",
                        column: x => x.ViewingId,
                        principalSchema: "screen",
                        principalTable: "viewings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "season_ratings",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Season = table.Column<int>(type: "integer", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    ViewingId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_season_ratings", x => x.Id);
                    table.CheckConstraint("ck_screen_season_rating", "\"Rating\" >= 0 AND \"Rating\" <= 10");
                    table.ForeignKey(
                        name: "FK_season_ratings_viewings_ViewingId",
                        column: x => x.ViewingId,
                        principalSchema: "screen",
                        principalTable: "viewings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_episode_ticks_ViewingId_EpisodeId",
                schema: "screen",
                table: "episode_ticks",
                columns: new[] { "ViewingId", "EpisodeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_episodes_TitleId_Season_Number",
                schema: "screen",
                table: "episodes",
                columns: new[] { "TitleId", "Season", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_season_ratings_ViewingId_Season",
                schema: "screen",
                table: "season_ratings",
                columns: new[] { "ViewingId", "Season" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_titles_HouseholdId_Title",
                schema: "screen",
                table: "titles",
                columns: new[] { "HouseholdId", "Title" });

            migrationBuilder.CreateIndex(
                name: "IX_titles_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "titles",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "ix_screen_viewings_one_in_progress",
                schema: "screen",
                table: "viewings",
                column: "TitleId",
                unique: true,
                filter: "\"Outcome\" = 'watching'");

            migrationBuilder.CreateIndex(
                name: "IX_viewings_TitleId_Position",
                schema: "screen",
                table: "viewings",
                columns: new[] { "TitleId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "episode_ticks",
                schema: "screen");

            migrationBuilder.DropTable(
                name: "episodes",
                schema: "screen");

            migrationBuilder.DropTable(
                name: "season_ratings",
                schema: "screen");

            migrationBuilder.DropTable(
                name: "viewings",
                schema: "screen");

            migrationBuilder.DropTable(
                name: "titles",
                schema: "screen");
        }
    }
}
