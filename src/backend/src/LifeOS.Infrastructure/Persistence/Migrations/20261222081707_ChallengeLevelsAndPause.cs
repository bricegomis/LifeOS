using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChallengeLevelsAndPause : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "LevelKeptOn",
                schema: "sports",
                table: "daily_challenges",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<List<int>>(
                name: "WeeklyLevels",
                schema: "sports",
                table: "daily_challenges",
                type: "integer[]",
                nullable: false,
                // The challenges already there start without levels.
                defaultValueSql: "'{}'");

            migrationBuilder.CreateTable(
                name: "challenge_pauses",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_challenge_pauses", x => x.Id);
                    table.CheckConstraint("ck_challenge_pause_period", "\"Until\" IS NULL OR \"Until\" >= \"From\"");
                    table.ForeignKey(
                        name: "FK_challenge_pauses_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_challenge_pauses_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "daily_challenge_weekly_targets",
                schema: "sports",
                columns: table => new
                {
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Target = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_challenge_weekly_targets", x => new { x.ChallengeId, x.ValidFrom });
                    table.CheckConstraint("ck_challenge_weekly_target", "\"Target\" > 0");
                    table.ForeignKey(
                        name: "FK_daily_challenge_weekly_targets_daily_challenges_ChallengeId",
                        column: x => x.ChallengeId,
                        principalSchema: "sports",
                        principalTable: "daily_challenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_challenge_pauses_HouseholdId_MemberProfileId",
                schema: "sports",
                table: "challenge_pauses",
                columns: new[] { "HouseholdId", "MemberProfileId" },
                unique: true,
                filter: "\"Until\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_challenge_pauses_MemberProfileId_HouseholdId",
                schema: "sports",
                table: "challenge_pauses",
                columns: new[] { "MemberProfileId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "challenge_pauses",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "daily_challenge_weekly_targets",
                schema: "sports");

            migrationBuilder.DropColumn(
                name: "LevelKeptOn",
                schema: "sports",
                table: "daily_challenges");

            migrationBuilder.DropColumn(
                name: "WeeklyLevels",
                schema: "sports",
                table: "daily_challenges");
        }
    }
}
