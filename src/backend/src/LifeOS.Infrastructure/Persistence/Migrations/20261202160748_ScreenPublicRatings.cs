using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScreenPublicRatings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImdbId",
                schema: "screen",
                table: "titles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImdbRating",
                schema: "screen",
                table: "titles",
                type: "numeric(3,1)",
                precision: 3,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ImdbVotes",
                schema: "screen",
                table: "titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Metacritic",
                schema: "screen",
                table: "titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RatingsCheckedAt",
                schema: "screen",
                table: "titles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RottenTomatoes",
                schema: "screen",
                table: "titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TmdbId",
                schema: "screen",
                table: "titles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TmdbRating",
                schema: "screen",
                table: "titles",
                type: "numeric(3,1)",
                precision: 3,
                scale: 1,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TmdbVotes",
                schema: "screen",
                table: "titles",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_titles_RatingsCheckedAt",
                schema: "screen",
                table: "titles",
                column: "RatingsCheckedAt");

            migrationBuilder.AddCheckConstraint(
                name: "ck_screen_title_public_ratings",
                schema: "screen",
                table: "titles",
                sql: "(\"TmdbRating\" IS NULL OR \"TmdbRating\" BETWEEN 0 AND 10) AND (\"ImdbRating\" IS NULL OR \"ImdbRating\" BETWEEN 0 AND 10) AND (\"RottenTomatoes\" IS NULL OR \"RottenTomatoes\" BETWEEN 0 AND 100) AND (\"Metacritic\" IS NULL OR \"Metacritic\" BETWEEN 0 AND 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_titles_RatingsCheckedAt",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_screen_title_public_ratings",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "ImdbId",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "ImdbRating",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "ImdbVotes",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "Metacritic",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "RatingsCheckedAt",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "RottenTomatoes",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "TmdbId",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "TmdbRating",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "TmdbVotes",
                schema: "screen",
                table: "titles");
        }
    }
}
