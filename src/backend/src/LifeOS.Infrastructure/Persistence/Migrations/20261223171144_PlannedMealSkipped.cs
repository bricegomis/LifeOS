using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlannedMealSkipped : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Not a rename: the values mean the opposite. A meal is now eaten unless noted « pas pris », so no mark is lost.
            migrationBuilder.DropColumn(
                name: "Eaten",
                schema: "planning",
                table: "meals");

            migrationBuilder.AddColumn<bool>(
                name: "Skipped",
                schema: "planning",
                table: "meals",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Skipped",
                schema: "planning",
                table: "meals");

            migrationBuilder.AddColumn<bool>(
                name: "Eaten",
                schema: "planning",
                table: "meals",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
