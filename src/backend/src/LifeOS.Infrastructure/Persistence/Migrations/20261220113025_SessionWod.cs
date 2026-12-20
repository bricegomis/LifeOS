using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SessionWod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sport_session_wod_movements",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Reps = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    LoadKg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    Scaled = table.Column<bool>(type: "boolean", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sport_session_wod_movements", x => x.Id);
                    table.CheckConstraint("ck_sport_session_wod_movement_load", "\"LoadKg\" IS NULL OR (\"LoadKg\" >= 0 AND \"LoadKg\" <= 1000)");
                    table.ForeignKey(
                        name: "FK_sport_session_wod_movements_exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalSchema: "sports",
                        principalTable: "exercises",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_sport_session_wod_movements_sport_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sports",
                        principalTable: "sport_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sport_session_wods",
                schema: "sports",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Format = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    TimeCapMinutes = table.Column<int>(type: "integer", nullable: true),
                    ScoreSeconds = table.Column<int>(type: "integer", nullable: true),
                    ScoreRounds = table.Column<int>(type: "integer", nullable: true),
                    ScoreReps = table.Column<int>(type: "integer", nullable: true),
                    ScoreLoadKg = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                    ScoreText = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sport_session_wods", x => x.SessionId);
                    table.CheckConstraint("ck_sport_session_wod_format", "\"Format\" IN ('fortime','amrap','emom','tabata','force','other')");
                    table.ForeignKey(
                        name: "FK_sport_session_wods_sport_sessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sports",
                        principalTable: "sport_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_wod_movements_ExerciseId",
                schema: "sports",
                table: "sport_session_wod_movements",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_wod_movements_SessionId_Position",
                schema: "sports",
                table: "sport_session_wod_movements",
                columns: new[] { "SessionId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_sport_session_wods_Name",
                schema: "sports",
                table: "sport_session_wods",
                column: "Name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sport_session_wod_movements",
                schema: "sports");

            migrationBuilder.DropTable(
                name: "sport_session_wods",
                schema: "sports");
        }
    }
}
