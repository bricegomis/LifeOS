using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExerciseProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exercise_proposals",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Warning = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RoutineId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoutineName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Days = table.Column<int>(type: "integer", nullable: false),
                    Moment = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_proposals", x => x.Id);
                    table.CheckConstraint("ck_exercise_proposal_moment", "\"Moment\" IS NULL OR \"Moment\" IN ('matin', 'midi', 'soir')");
                    table.CheckConstraint("ck_exercise_proposal_target", "(\"RoutineId\" IS NULL) <> (\"RoutineName\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_exercise_proposals_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exercise_proposals_member_profiles_MemberProfileId_Househol~",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exercise_proposals_routines_RoutineId_HouseholdId",
                        columns: x => new { x.RoutineId, x.HouseholdId },
                        principalSchema: "sports",
                        principalTable: "routines",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "exercise_proposal_lines",
                schema: "sports",
                columns: table => new
                {
                    Position = table.Column<int>(type: "integer", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: true),
                    CatalogId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Sets = table.Column<int>(type: "integer", nullable: false),
                    Target = table.Column<int>(type: "integer", nullable: false),
                    LoadKg = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    Why = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_proposal_lines", x => new { x.ProposalId, x.Position });
                    table.CheckConstraint("ck_exercise_proposal_line_source", "(\"ExerciseId\" IS NULL) <> (\"CatalogId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_exercise_proposal_lines_exercise_proposals_ProposalId",
                        column: x => x.ProposalId,
                        principalSchema: "sports",
                        principalTable: "exercise_proposals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_exercise_proposal_lines_exercises_ExerciseId_HouseholdId",
                        columns: x => new { x.ExerciseId, x.HouseholdId },
                        principalSchema: "sports",
                        principalTable: "exercises",
                        principalColumns: new[] { "Id", "HouseholdId" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposal_lines_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_proposal_lines",
                columns: new[] { "ExerciseId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposals_HouseholdId",
                schema: "sports",
                table: "exercise_proposals",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposals_MemberProfileId_HouseholdId",
                schema: "sports",
                table: "exercise_proposals",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposals_RoutineId_HouseholdId",
                schema: "sports",
                table: "exercise_proposals",
                columns: new[] { "RoutineId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exercise_proposal_lines",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "exercise_proposals",
                schema: "sports");
        }
    }
}
