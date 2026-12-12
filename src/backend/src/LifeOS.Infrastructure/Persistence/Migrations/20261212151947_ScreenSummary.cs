using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScreenSummary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Summary",
                schema: "screen",
                table: "titles",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SummaryFromTmdb",
                schema: "screen",
                table: "titles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Titles already looked up are asked again by the hourly refresh, which now keeps TMDB's French synopsis.
            migrationBuilder.Sql("UPDATE screen.titles SET \"RatingsCheckedAt\" = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Summary",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "SummaryFromTmdb",
                schema: "screen",
                table: "titles");
        }
    }
}
