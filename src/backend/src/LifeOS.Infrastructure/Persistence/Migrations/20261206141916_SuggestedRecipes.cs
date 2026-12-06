using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SuggestedRecipes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RejectReason",
                schema: "food",
                table: "recipes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RejectedOn",
                schema: "food",
                table: "recipes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "State",
                schema: "food",
                table: "recipes",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "library");

            migrationBuilder.AddColumn<List<Guid>>(
                name: "SuggestedFor",
                schema: "food",
                table: "recipes",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.AddColumn<DateOnly>(
                name: "SuggestedOn",
                schema: "food",
                table: "recipes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuggestionReason",
                schema: "food",
                table: "recipes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_recipes_HouseholdId_State",
                schema: "food",
                table: "recipes",
                columns: new[] { "HouseholdId", "State" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_recipe_archived_in_library",
                schema: "food",
                table: "recipes",
                sql: "NOT \"IsArchived\" OR \"State\" = 'library'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recipe_state",
                schema: "food",
                table: "recipes",
                sql: "\"State\" IN ('library', 'suggested', 'rejected')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_recipes_HouseholdId_State",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recipe_archived_in_library",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recipe_state",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "RejectReason",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "RejectedOn",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "State",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "SuggestedFor",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "SuggestedOn",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "SuggestionReason",
                schema: "food",
                table: "recipes");
        }
    }
}
