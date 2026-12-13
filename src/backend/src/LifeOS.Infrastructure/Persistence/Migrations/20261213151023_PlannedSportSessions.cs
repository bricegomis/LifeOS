using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlannedSportSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sessions",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    Sport = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                    TemplateName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RoutineId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoutineName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DistanceKm = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RemindMinutesBefore = table.Column<int>(type: "integer", nullable: true),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Decision = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    RefuseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    OutcomeReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DoneSessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessions", x => x.Id);
                    table.CheckConstraint("ck_planned_session_content", "NOT (\"TemplateId\" IS NOT NULL AND \"RoutineId\" IS NOT NULL)");
                    table.CheckConstraint("ck_planned_session_decision", "(\"ProposalId\" IS NULL AND \"Decision\" IS NULL) OR (\"ProposalId\" IS NOT NULL AND \"Decision\" IN ('pending', 'accepted', 'refused', 'expired'))");
                    table.CheckConstraint("ck_planned_session_distance", "\"DistanceKm\" IS NULL OR (\"DistanceKm\" >= 0 AND \"DistanceKm\" <= 1000)");
                    table.CheckConstraint("ck_planned_session_hours", "\"Start\" >= TIME '06:00' AND \"DurationMinutes\" >= 15 AND EXTRACT(EPOCH FROM \"Start\") / 60 + \"DurationMinutes\" <= 1260");
                    table.CheckConstraint("ck_planned_session_outcome", "\"Outcome\" IS NULL OR \"Outcome\" IN ('done', 'notdone')");
                    table.CheckConstraint("ck_planned_session_remind", "\"RemindMinutesBefore\" IS NULL OR \"RemindMinutesBefore\" IN (0, 15, 60)");
                    table.ForeignKey(
                        name: "FK_sessions_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_sessions_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_sessions_proposals_ProposalId_HouseholdId",
                        columns: x => new { x.ProposalId, x.HouseholdId },
                        principalSchema: "planning",
                        principalTable: "proposals",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sessions_HouseholdId_Date",
                schema: "planning",
                table: "sessions",
                columns: new[] { "HouseholdId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_sessions_MemberProfileId_HouseholdId",
                schema: "planning",
                table: "sessions",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_sessions_ProposalId",
                schema: "planning",
                table: "sessions",
                column: "ProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_sessions_ProposalId_HouseholdId",
                schema: "planning",
                table: "sessions",
                columns: new[] { "ProposalId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sessions",
                schema: "planning");
        }
    }
}
