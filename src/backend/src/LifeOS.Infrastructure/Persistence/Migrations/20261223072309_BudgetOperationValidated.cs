using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BudgetOperationValidated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Validated",
                schema: "budget",
                table: "operations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // The user already chose the line of what was classified by hand.
            migrationBuilder.Sql("UPDATE budget.operations SET \"Validated\" = TRUE WHERE \"ClassifiedBy\" = 'hand' AND \"LineId\" IS NOT NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_budget_operation_validated",
                schema: "budget",
                table: "operations",
                sql: "NOT \"Validated\" OR \"LineId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_budget_operation_validated",
                schema: "budget",
                table: "operations");

            migrationBuilder.DropColumn(
                name: "Validated",
                schema: "budget",
                table: "operations");
        }
    }
}
