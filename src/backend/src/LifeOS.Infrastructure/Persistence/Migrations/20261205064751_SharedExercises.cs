using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedExercises : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exercise_completions_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_completions");

            migrationBuilder.DropForeignKey(
                name: "FK_exercise_proposal_lines_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropForeignKey(
                name: "FK_routine_lines_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "routine_lines");

            migrationBuilder.DropIndex(
                name: "IX_routine_lines_ExerciseId_HouseholdId",
                schema: "sports",
                table: "routine_lines");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_exercises_Id_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_HouseholdId_CatalogId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercise_proposal_lines_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_proposal_line_source",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.DropIndex(
                name: "IX_exercise_completions_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_completions");

            // ADR 0028 amended: shared exercises are rows without a household, added at startup from the catalogue.
            // A household's former copy of a catalogue exercise stays as its own exercise; a pending proposal pointing
            // to a catalogue entry is dropped (proposals are transient, nothing else depends on them).
            migrationBuilder.Sql("""
                DELETE FROM sports.exercise_proposals p
                WHERE EXISTS (SELECT 1 FROM sports.exercise_proposal_lines l WHERE l."ProposalId" = p."Id" AND l."ExerciseId" IS NULL);
                UPDATE sports.exercises SET "CatalogId" = NULL WHERE "HouseholdId" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "CatalogId",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.AlterColumn<Guid>(
                name: "HouseholdId",
                schema: "sports",
                table: "exercises",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_routine_lines_ExerciseId",
                schema: "sports",
                table: "routine_lines",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_exercises_CatalogId",
                schema: "sports",
                table: "exercises",
                column: "CatalogId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exercises_EasierExerciseId",
                schema: "sports",
                table: "exercises",
                column: "EasierExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_exercises_HarderExerciseId",
                schema: "sports",
                table: "exercises",
                column: "HarderExerciseId");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_shared",
                schema: "sports",
                table: "exercises",
                sql: "(\"HouseholdId\" IS NULL) = (\"CatalogId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposal_lines_ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines",
                column: "ExerciseId");

            migrationBuilder.CreateIndex(
                name: "IX_exercise_completions_ExerciseId",
                schema: "sports",
                table: "exercise_completions",
                column: "ExerciseId");

            migrationBuilder.AddForeignKey(
                name: "FK_exercise_completions_exercises_ExerciseId",
                schema: "sports",
                table: "exercise_completions",
                column: "ExerciseId",
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_exercise_proposal_lines_exercises_ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines",
                column: "ExerciseId",
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_exercises_exercises_EasierExerciseId",
                schema: "sports",
                table: "exercises",
                column: "EasierExerciseId",
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_exercises_exercises_HarderExerciseId",
                schema: "sports",
                table: "exercises",
                column: "HarderExerciseId",
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_routine_lines_exercises_ExerciseId",
                schema: "sports",
                table: "routine_lines",
                column: "ExerciseId",
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exercise_completions_exercises_ExerciseId",
                schema: "sports",
                table: "exercise_completions");

            migrationBuilder.DropForeignKey(
                name: "FK_exercise_proposal_lines_exercises_ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_EasierExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_HarderExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropForeignKey(
                name: "FK_routine_lines_exercises_ExerciseId",
                schema: "sports",
                table: "routine_lines");

            migrationBuilder.DropIndex(
                name: "IX_routine_lines_ExerciseId",
                schema: "sports",
                table: "routine_lines");

            migrationBuilder.DropIndex(
                name: "IX_exercises_CatalogId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_EasierExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_HarderExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_shared",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercise_proposal_lines_ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines");

            migrationBuilder.DropIndex(
                name: "IX_exercise_completions_ExerciseId",
                schema: "sports",
                table: "exercise_completions");

            migrationBuilder.AlterColumn<Guid>(
                name: "HouseholdId",
                schema: "sports",
                table: "exercises",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ExerciseId",
                schema: "sports",
                table: "exercise_proposal_lines",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "CatalogId",
                schema: "sports",
                table: "exercise_proposal_lines",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_exercises_Id_HouseholdId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "Id", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_routine_lines_ExerciseId_HouseholdId",
                schema: "sports",
                table: "routine_lines",
                columns: new[] { "ExerciseId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "EasierExerciseId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "HarderExerciseId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercises_HouseholdId_CatalogId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "HouseholdId", "CatalogId" });

            migrationBuilder.CreateIndex(
                name: "IX_exercise_proposal_lines_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_proposal_lines",
                columns: new[] { "ExerciseId", "HouseholdId" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_proposal_line_source",
                schema: "sports",
                table: "exercise_proposal_lines",
                sql: "(\"ExerciseId\" IS NULL) <> (\"CatalogId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_exercise_completions_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_completions",
                columns: new[] { "ExerciseId", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_exercise_completions_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_completions",
                columns: new[] { "ExerciseId", "HouseholdId" },
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_exercise_proposal_lines_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "exercise_proposal_lines",
                columns: new[] { "ExerciseId", "HouseholdId" },
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumns: new[] { "Id", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_exercises_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "EasierExerciseId", "HouseholdId" },
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumns: new[] { "Id", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_exercises_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises",
                columns: new[] { "HarderExerciseId", "HouseholdId" },
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumns: new[] { "Id", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_routine_lines_exercises_ExerciseId_HouseholdId",
                schema: "sports",
                table: "routine_lines",
                columns: new[] { "ExerciseId", "HouseholdId" },
                principalSchema: "sports",
                principalTable: "exercises",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
