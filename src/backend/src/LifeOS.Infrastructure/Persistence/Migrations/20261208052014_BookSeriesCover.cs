using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BookSeriesCover : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageContentType",
                schema: "reading",
                table: "series",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                schema: "reading",
                table: "series",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_book_series_image",
                schema: "reading",
                table: "series",
                sql: "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_book_series_image",
                schema: "reading",
                table: "series");

            migrationBuilder.DropColumn(
                name: "ImageContentType",
                schema: "reading",
                table: "series");

            migrationBuilder.DropColumn(
                name: "ImagePath",
                schema: "reading",
                table: "series");
        }
    }
}
