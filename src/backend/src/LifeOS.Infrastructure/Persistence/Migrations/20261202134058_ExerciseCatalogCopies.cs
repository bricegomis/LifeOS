using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExerciseCatalogCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CatalogId",
                schema: "sports",
                table: "exercises",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_exercises_HouseholdId_CatalogId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "HouseholdId", "CatalogId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_exercises_HouseholdId_CatalogId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "CatalogId",
                schema: "sports",
                table: "exercises");
        }
    }
}
