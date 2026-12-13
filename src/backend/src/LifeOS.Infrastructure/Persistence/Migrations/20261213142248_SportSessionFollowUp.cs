using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SportSessionFollowUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_weekly_goal_kind",
                schema: "sports",
                table: "weekly_goals");

            migrationBuilder.AddColumn<DateOnly>(
                name: "GrowthFrom",
                schema: "sports",
                table: "weekly_goals",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "GrowthPercent",
                schema: "sports",
                table: "weekly_goals",
                type: "numeric(4,1)",
                precision: 4,
                scale: 1,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "guidelines",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guidelines", x => x.Id);
                    table.CheckConstraint("ck_sport_guidelines_updated_by", "\"UpdatedBy\" IN ('user', 'assistant')");
                    table.ForeignKey(
                        name: "FK_guidelines_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_guidelines_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sport_session_aftermaths",
                schema: "sports",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Zones = table.Column<string[]>(type: "text[]", nullable: false),
                    MaxIntensity = table.Column<int>(type: "integer", nullable: false),
                    Days = table.Column<int>(type: "integer", nullable: false),
                    PreventedTraining = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NotedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sport_session_aftermaths", x => x.SessionId);
                    table.CheckConstraint("ck_sport_session_aftermath_values", "\"MaxIntensity\" >= 1 AND \"MaxIntensity\" <= 10 AND \"Days\" >= 1 AND \"Days\" <= 14");
                    table.CheckConstraint("ck_sport_session_aftermath_zones", "cardinality(\"Zones\") > 0");
                    table.ForeignKey(
                        name: "FK_sport_session_aftermaths_sport_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sports",
                        principalTable: "sport_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sport_session_loads",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    LoadKg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    Sets = table.Column<int>(type: "integer", nullable: true),
                    Reps = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sport_session_loads", x => x.Id);
                    table.CheckConstraint("ck_sport_session_load_values", "(\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 1000)) AND (\"Sets\" IS NULL OR (\"Sets\" >= 1 AND \"Sets\" <= 50)) AND (\"Reps\" IS NULL OR (\"Reps\" >= 1 AND \"Reps\" <= 1000))");
                    table.ForeignKey(
                        name: "FK_sport_session_loads_exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalSchema: "sports",
                        principalTable: "exercises",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_sport_session_loads_sport_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sports",
                        principalTable: "sport_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sport_session_photos",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ImagePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sport_session_photos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sport_session_photos_sport_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sports",
                        principalTable: "sport_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_goal_growth",
                schema: "sports",
                table: "weekly_goals",
                sql: "(\"GrowthPercent\" IS NULL AND \"GrowthFrom\" IS NULL) OR (\"Kind\" = 'volume' AND \"GrowthPercent\" > 0 AND \"GrowthPercent\" <= 20 AND \"GrowthFrom\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_goal_kind",
                schema: "sports",
                table: "weekly_goals",
                sql: "(\"Kind\" = 'template' AND \"TemplateId\" IS NOT NULL) OR (\"Kind\" = 'sport' AND \"Sport\" IN ('running', 'walking', 'hiking', 'cycling', 'swimming', 'strength', 'crossfit', 'bodyweight', 'mobility', 'team_sport', 'racket', 'other')) OR \"Kind\" = 'sessions' OR (\"Kind\" = 'volume' AND \"Unit\" IN ('kcal', 'km', 'hours') AND (\"Sport\" IS NULL OR \"Sport\" IN ('running', 'walking', 'hiking', 'cycling', 'swimming', 'strength', 'crossfit', 'bodyweight', 'mobility', 'team_sport', 'racket', 'other')))");

            migrationBuilder.CreateIndex(
                name: "IX_guidelines_HouseholdId_MemberProfileId",
                schema: "sports",
                table: "guidelines",
                columns: new[] { "HouseholdId", "MemberProfileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guidelines_MemberProfileId_HouseholdId",
                schema: "sports",
                table: "guidelines",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_loads_ExerciseId",
                schema: "sports",
                table: "sport_session_loads",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_loads_SessionId_Position",
                schema: "sports",
                table: "sport_session_loads",
                columns: new[] { "SessionId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_photos_SessionId_Position",
                schema: "sports",
                table: "sport_session_photos",
                columns: new[] { "SessionId", "Position" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "guidelines",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "sport_session_aftermaths",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "sport_session_loads",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "sport_session_photos",
                schema: "sports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_weekly_goal_growth",
                schema: "sports",
                table: "weekly_goals");

            migrationBuilder.DropCheckConstraint(
                name: "ck_weekly_goal_kind",
                schema: "sports",
                table: "weekly_goals");

            migrationBuilder.DropColumn(
                name: "GrowthFrom",
                schema: "sports",
                table: "weekly_goals");

            migrationBuilder.DropColumn(
                name: "GrowthPercent",
                schema: "sports",
                table: "weekly_goals");

            migrationBuilder.AddCheckConstraint(
                name: "ck_weekly_goal_kind",
                schema: "sports",
                table: "weekly_goals",
                sql: "(\"Kind\" = 'template' AND \"TemplateId\" IS NOT NULL) OR (\"Kind\" = 'sport' AND \"Sport\" IN ('running', 'walking', 'hiking', 'cycling', 'swimming', 'strength', 'crossfit', 'bodyweight', 'mobility', 'team_sport', 'racket', 'other')) OR \"Kind\" = 'sessions' OR (\"Kind\" = 'volume' AND \"Unit\" IN ('kcal', 'km', 'hours'))");
        }
    }
}
