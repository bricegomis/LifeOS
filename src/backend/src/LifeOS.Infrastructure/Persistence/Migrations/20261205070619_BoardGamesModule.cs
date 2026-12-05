using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BoardGamesModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "games");

            migrationBuilder.CreateTable(
                name: "games",
                schema: "games",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    BaseGameId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    MinPlayers = table.Column<int>(type: "integer", nullable: true),
                    MaxPlayers = table.Column<int>(type: "integer", nullable: true),
                    MinMinutes = table.Column<int>(type: "integer", nullable: true),
                    MaxMinutes = table.Column<int>(type: "integer", nullable: true),
                    MinAge = table.Column<int>(type: "integer", nullable: true),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    Authors = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Publisher = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    categories = table.Column<List<string>>(type: "text[]", nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    State = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    VeryWanted = table.Column<bool>(type: "boolean", nullable: false),
                    GoneOn = table.Column<DateOnly>(type: "date", nullable: true),
                    GoneReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NotWantedReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SuggestedOn = table.Column<DateOnly>(type: "date", nullable: true),
                    SuggestionReason = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    ImagePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BggId = table.Column<int>(type: "integer", nullable: true),
                    BggRating = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: true),
                    BggVotes = table.Column<int>(type: "integer", nullable: true),
                    BggRank = table.Column<int>(type: "integer", nullable: true),
                    BggCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_games", x => x.Id);
                    table.UniqueConstraint("AK_games_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.CheckConstraint("ck_board_game_bgg_rating", "\"BggRating\" IS NULL OR \"BggRating\" BETWEEN 0 AND 10");
                    table.CheckConstraint("ck_board_game_image", "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
                    table.CheckConstraint("ck_board_game_minutes", "(\"MinMinutes\" IS NULL OR \"MinMinutes\" >= 1) AND (\"MaxMinutes\" IS NULL OR \"MaxMinutes\" >= 1) AND (\"MinMinutes\" IS NULL OR \"MaxMinutes\" IS NULL OR \"MinMinutes\" <= \"MaxMinutes\")");
                    table.CheckConstraint("ck_board_game_not_self_extension", "\"BaseGameId\" IS NULL OR \"BaseGameId\" <> \"Id\"");
                    table.CheckConstraint("ck_board_game_players", "(\"MinPlayers\" IS NULL OR \"MinPlayers\" >= 1) AND (\"MaxPlayers\" IS NULL OR \"MaxPlayers\" >= 1) AND (\"MinPlayers\" IS NULL OR \"MaxPlayers\" IS NULL OR \"MinPlayers\" <= \"MaxPlayers\")");
                    table.CheckConstraint("ck_board_game_state", "\"State\" IN ('suggested', 'home', 'wanted', 'gone', 'notwanted')");
                    table.CheckConstraint("ck_board_game_suggestion", "(\"State\" = 'suggested') = (\"SuggestedOn\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_games_games_BaseGameId_HouseholdId",
                        columns: x => new { x.BaseGameId, x.HouseholdId },
                        principalSchema: "games",
                        principalTable: "games",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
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
                schema: "games",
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
                    table.PrimaryKey("PK_ratings", x => x.Id);
                    table.CheckConstraint("ck_board_game_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                    table.CheckConstraint("ck_board_game_rating_given", "\"Rating\" IS NOT NULL OR \"Comment\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ratings_games_GameId",
                        column: x => x.GameId,
                        principalSchema: "games",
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
                name: "IX_games_BaseGameId_HouseholdId",
                schema: "games",
                table: "games",
                columns: new[] { "BaseGameId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_games_BggCheckedAt",
                schema: "games",
                table: "games",
                column: "BggCheckedAt");

            migrationBuilder.CreateIndex(
                name: "IX_games_HouseholdId_Name",
                schema: "games",
                table: "games",
                columns: new[] { "HouseholdId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_ratings_GameId_MemberProfileId",
                schema: "games",
                table: "ratings",
                columns: new[] { "GameId", "MemberProfileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ratings_MemberProfileId_HouseholdId",
                schema: "games",
                table: "ratings",
                columns: new[] { "MemberProfileId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ratings",
                schema: "games");

            migrationBuilder.DropTable(
                name: "games",
                schema: "games");
        }
    }
}
