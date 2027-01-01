using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RoutineNudges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly[]>(
                name: "RoutineNudgesAt",
                schema: "reminders",
                table: "settings",
                type: "time without time zone[]",
                nullable: false,
                // Accounts already set up get the default times, like a new one.
                defaultValue: new TimeOnly[] { new(12, 0), new(15, 0), new(18, 0) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RoutineNudgesAt",
                schema: "reminders",
                table: "settings");
        }
    }
}
