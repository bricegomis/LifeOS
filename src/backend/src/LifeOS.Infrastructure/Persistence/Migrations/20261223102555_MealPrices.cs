using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MealPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "reference_store_id",
                schema: "food",
                table: "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimateNote",
                schema: "food",
                table: "meal_elements",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedCost",
                schema: "food",
                table: "meal_elements",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Quantity",
                schema: "food",
                table: "meal_elements",
                type: "numeric(16,6)",
                precision: 16,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                schema: "food",
                table: "meal_elements",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowsMeals",
                schema: "budget",
                table: "lines",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_products_reference_store_id_household_id",
                schema: "food",
                table: "products",
                columns: new[] { "reference_store_id", "household_id" });

            migrationBuilder.CreateIndex(
                name: "ux_product_usual_of_food",
                schema: "food",
                table: "products",
                column: "food_id",
                unique: true,
                filter: "reference_store_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_products_stores_reference_store_id_household_id",
                schema: "food",
                table: "products",
                columns: new[] { "reference_store_id", "household_id" },
                principalSchema: "food",
                principalTable: "stores",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_products_stores_reference_store_id_household_id",
                schema: "food",
                table: "products");

            migrationBuilder.DropIndex(
                name: "IX_products_reference_store_id_household_id",
                schema: "food",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ux_product_usual_of_food",
                schema: "food",
                table: "products");

            migrationBuilder.DropColumn(
                name: "reference_store_id",
                schema: "food",
                table: "products");

            migrationBuilder.DropColumn(
                name: "EstimateNote",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "EstimatedCost",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "Quantity",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "Unit",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "ShowsMeals",
                schema: "budget",
                table: "lines");
        }
    }
}
