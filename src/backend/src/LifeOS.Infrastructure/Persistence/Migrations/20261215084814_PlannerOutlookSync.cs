using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlannerOutlookSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "outlook_connections",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Account = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    ProtectedRefreshToken = table.Column<string>(type: "text", nullable: true),
                    CalendarId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    CalendarName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailingSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NeedsReconnect = table.Column<bool>(type: "boolean", nullable: false),
                    SignInDeviceCode = table.Column<string>(type: "text", nullable: true),
                    SignInUserCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    SignInUri = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SignInExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SignInIntervalSeconds = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outlook_connections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_outlook_connections_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "outlook_events",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EventId = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outlook_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_outlook_events_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_outlook_connections_HouseholdId",
                schema: "planning",
                table: "outlook_connections",
                column: "HouseholdId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_outlook_events_HouseholdId_Key",
                schema: "planning",
                table: "outlook_events",
                columns: new[] { "HouseholdId", "Key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "outlook_connections",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "outlook_events",
                schema: "planning");
        }
    }
}
