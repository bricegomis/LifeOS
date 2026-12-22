using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "SuggestedOn",
                schema: "reading",
                table: "books",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuggestionReason",
                schema: "reading",
                table: "books",
                type: "character varying(600)",
                maxLength: 600,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_book_suggestion",
                schema: "reading",
                table: "books",
                sql: "\"SuggestedOn\" IS NULL OR (\"SuggestionReason\" IS NOT NULL AND NOT \"NotWanted\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_book_suggestion",
                schema: "reading",
                table: "books");

            migrationBuilder.DropColumn(
                name: "SuggestedOn",
                schema: "reading",
                table: "books");

            migrationBuilder.DropColumn(
                name: "SuggestionReason",
                schema: "reading",
                table: "books");
        }
    }
}
