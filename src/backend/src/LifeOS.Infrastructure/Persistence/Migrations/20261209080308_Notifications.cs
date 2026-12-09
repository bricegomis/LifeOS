using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Notifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "DueAt",
                schema: "tasks",
                table: "todos",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RemindMinutesBefore",
                schema: "tasks",
                table: "todos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TimedTasks",
                schema: "reminders",
                table: "settings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "At",
                schema: "tasks",
                table: "routines",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RemindMinutesBefore",
                schema: "tasks",
                table: "routines",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "notifications",
                schema: "reminders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_notifications_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_notifications_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "households",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notifications_HouseholdId_OwnerUserId_Key",
                schema: "reminders",
                table: "notifications",
                columns: new[] { "HouseholdId", "OwnerUserId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_HouseholdId_OwnerUserId_SentAt",
                schema: "reminders",
                table: "notifications",
                columns: new[] { "HouseholdId", "OwnerUserId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_notifications_OwnerUserId",
                schema: "reminders",
                table: "notifications",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_SentAt",
                schema: "reminders",
                table: "notifications",
                column: "SentAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notifications",
                schema: "reminders");

            migrationBuilder.DropColumn(
                name: "DueAt",
                schema: "tasks",
                table: "todos");

            migrationBuilder.DropColumn(
                name: "RemindMinutesBefore",
                schema: "tasks",
                table: "todos");

            migrationBuilder.DropColumn(
                name: "TimedTasks",
                schema: "reminders",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "At",
                schema: "tasks",
                table: "routines");

            migrationBuilder.DropColumn(
                name: "RemindMinutesBefore",
                schema: "tasks",
                table: "routines");
        }
    }
}
