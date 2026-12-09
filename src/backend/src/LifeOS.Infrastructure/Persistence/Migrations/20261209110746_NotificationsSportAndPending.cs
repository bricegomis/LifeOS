using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationsSportAndPending : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Goals",
                schema: "reminders",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PendingBank",
                schema: "reminders",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PendingGarmin",
                schema: "reminders",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PendingProposals",
                schema: "reminders",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "StreakAt",
                schema: "reminders",
                table: "settings",
                type: "time without time zone",
                nullable: true,
                defaultValue: new TimeOnly(20, 0));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Goals",
                schema: "reminders",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "PendingBank",
                schema: "reminders",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "PendingGarmin",
                schema: "reminders",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "PendingProposals",
                schema: "reminders",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "StreakAt",
                schema: "reminders",
                table: "settings");
        }
    }
}
