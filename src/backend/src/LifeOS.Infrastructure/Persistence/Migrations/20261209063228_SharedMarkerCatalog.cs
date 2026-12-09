using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedMarkerCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_markers_OwnerUserId",
                schema: "health",
                table: "markers");

            migrationBuilder.AddColumn<DateOnly>(
                name: "BirthDate",
                schema: "households",
                table: "member_profiles",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sex",
                schema: "households",
                table: "member_profiles",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "FrequencyMonths",
                schema: "health",
                table: "markers",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "CatalogKey",
                schema: "health",
                table: "markers",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetReason",
                schema: "health",
                table: "markers",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LabMax",
                schema: "health",
                table: "analysis_values",
                type: "numeric(14,4)",
                precision: 14,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LabMin",
                schema: "health",
                table: "analysis_values",
                type: "numeric(14,4)",
                precision: 14,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                schema: "health",
                table: "analysis_values",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            // Every value so far was typed in its marker's unit (ADR 0033 keeps the report's unit on each value).
            migrationBuilder.Sql("""
                UPDATE health.analysis_values AS v SET "Unit" = m."Unit"
                FROM health.markers AS m WHERE m."Id" = v."MarkerId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_markers_OwnerUserId_CatalogKey",
                schema: "health",
                table: "markers",
                columns: new[] { "OwnerUserId", "CatalogKey" },
                unique: true,
                filter: "\"CatalogKey\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_markers_OwnerUserId_CatalogKey",
                schema: "health",
                table: "markers");

            migrationBuilder.DropColumn(
                name: "BirthDate",
                schema: "households",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "Sex",
                schema: "households",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "CatalogKey",
                schema: "health",
                table: "markers");

            migrationBuilder.DropColumn(
                name: "TargetReason",
                schema: "health",
                table: "markers");

            migrationBuilder.DropColumn(
                name: "LabMax",
                schema: "health",
                table: "analysis_values");

            migrationBuilder.DropColumn(
                name: "LabMin",
                schema: "health",
                table: "analysis_values");

            migrationBuilder.DropColumn(
                name: "Unit",
                schema: "health",
                table: "analysis_values");

            migrationBuilder.AlterColumn<int>(
                name: "FrequencyMonths",
                schema: "health",
                table: "markers",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_markers_OwnerUserId",
                schema: "health",
                table: "markers",
                column: "OwnerUserId");
        }
    }
}
