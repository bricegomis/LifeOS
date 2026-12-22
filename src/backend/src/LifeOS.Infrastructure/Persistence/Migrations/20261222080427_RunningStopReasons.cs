using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RunningStopReasons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "running_stop_reasons",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastRunOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_running_stop_reasons", x => x.Id);
                    table.CheckConstraint("ck_sport_running_stop_reasons_reason", "\"Reason\" IN ('injury', 'illness', 'holiday', 'other')");
                    table.ForeignKey(
                        name: "FK_running_stop_reasons_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_running_stop_reasons_member_profiles_MemberProfileId_Househ~",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_running_stop_reasons_HouseholdId_MemberProfileId_LastRunOn",
                schema: "sports",
                table: "running_stop_reasons",
                columns: new[] { "HouseholdId", "MemberProfileId", "LastRunOn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_running_stop_reasons_MemberProfileId_HouseholdId",
                schema: "sports",
                table: "running_stop_reasons",
                columns: new[] { "MemberProfileId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "running_stop_reasons",
                schema: "sports");
        }
    }
}
