using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VideoGames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "videogames");

            migrationBuilder.CreateTable(
                name: "games",
                schema: "videogames",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    Developer = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Publisher = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    platforms = table.Column<List<string>>(type: "text[]", nullable: false),
                    genres = table.Column<List<string>>(type: "text[]", nullable: false),
                    MinPlayers = table.Column<int>(type: "integer", nullable: true),
                    MaxPlayers = table.Column<int>(type: "integer", nullable: true),
                    modes = table.Column<List<string>>(type: "text[]", nullable: false),
                    Pegi = table.Column<int>(type: "integer", nullable: true),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    State = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    VeryWanted = table.Column<bool>(type: "boolean", nullable: false),
                    DroppedReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NotWantedReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SuggestedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestionReason = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    HoursPlayed = table.Column<decimal>(type: "numeric(6,1)", precision: 6, scale: 1, nullable: true),
                    Progress = table.Column<int>(type: "integer", nullable: true),
                    LastPlayedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    finished_on = table.Column<List<DateOnly>>(type: "date[]", nullable: false),
                    ImagePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_games1", x => x.Id);
                    table.UniqueConstraint("AK_games_Id_HouseholdId1", x => new { x.Id, x.HouseholdId });
                    table.CheckConstraint("ck_video_game_hours", "\"HoursPlayed\" IS NULL OR \"HoursPlayed\" >= 0");
                    table.CheckConstraint("ck_video_game_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
                    table.CheckConstraint("ck_video_game_pegi", "\"Pegi\" IS NULL OR \"Pegi\" IN (3, 7, 12, 16, 18)");
                    table.CheckConstraint("ck_video_game_players", "(\"MinPlayers\" IS NULL OR \"MinPlayers\" >= 1) AND (\"MaxPlayers\" IS NULL OR \"MaxPlayers\" >= 1) AND (\"MinPlayers\" IS NULL OR \"MaxPlayers\" IS NULL OR \"MinPlayers\" <= \"MaxPlayers\")");
                    table.CheckConstraint("ck_video_game_progress", "\"Progress\" IS NULL OR \"Progress\" BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_video_game_state", "\"State\" IN ('suggested', 'wanted', 'toplay', 'playing', 'done', 'dropped', 'notwanted')");
                    table.CheckConstraint("ck_video_game_suggestion", "(\"State\" = 'suggested') = (\"SuggestedOn\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_games_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ratings",
                schema: "videogames",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ratings1", x => x.Id);
                    table.CheckConstraint("ck_video_game_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                    table.CheckConstraint("ck_video_game_rating_given", "\"Rating\" IS NOT NULL OR \"Comment\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ratings_games_GameId",
                        column: x => x.GameId,
                        principalSchema: "videogames",
                        principalTable: "games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ratings_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_games_HouseholdId_Title",
                schema: "videogames",
                table: "games",
                columns: new[] { "HouseholdId", "Title" });

            migrationBuilder.CreateIndex(
                name: "IX_ratings_GameId_MemberProfileId1",
                schema: "videogames",
                table: "ratings",
                columns: new[] { "GameId", "MemberProfileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ratings_MemberProfileId_HouseholdId1",
                schema: "videogames",
                table: "ratings",
                columns: new[] { "MemberProfileId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_games_households_HouseholdId",
                schema: "games",
                table: "games");

            migrationBuilder.DropForeignKey(
                name: "FK_ratings_member_profiles_MemberProfileId_HouseholdId",
                schema: "games",
                table: "ratings");

            migrationBuilder.DropTable(
                name: "ratings",
                schema: "videogames");

            migrationBuilder.DropTable(
                name: "games",
                schema: "videogames");
        }
    }
}
