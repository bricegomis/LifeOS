using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VideoGamesIgdb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IgdbCheckedAt",
                schema: "videogames",
                table: "games",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IgdbCriticRating",
                schema: "videogames",
                table: "games",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IgdbId",
                schema: "videogames",
                table: "games",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IgdbRating",
                schema: "videogames",
                table: "games",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IgdbUrl",
                schema: "videogames",
                table: "games",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IgdbVotes",
                schema: "videogames",
                table: "games",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_games_IgdbCheckedAt",
                schema: "videogames",
                table: "games",
                column: "IgdbCheckedAt");

            migrationBuilder.AddCheckConstraint(
                name: "ck_video_game_igdb",
                schema: "videogames",
                table: "games",
                sql: "(\"IgdbRating\" IS NULL OR \"IgdbRating\" BETWEEN 0 AND 100) AND (\"IgdbCriticRating\" IS NULL OR \"IgdbCriticRating\" BETWEEN 0 AND 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_games_IgdbCheckedAt",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropCheckConstraint(
                name: "ck_video_game_igdb",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbCheckedAt",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbCriticRating",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbId",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbRating",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbUrl",
                schema: "videogames",
                table: "games");

            migrationBuilder.DropColumn(
                name: "IgdbVotes",
                schema: "videogames",
                table: "games");
        }
    }
}
