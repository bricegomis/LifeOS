using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExerciseKindCrossfit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises",
                sql: "\"Kind\" IS NULL OR \"Kind\" IN ('strength', 'core', 'mobility', 'stretch', 'cardio', 'crossfit')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises",
                sql: "\"Kind\" IS NULL OR \"Kind\" IN ('strength', 'core', 'mobility', 'stretch', 'cardio')");
        }
    }
}
