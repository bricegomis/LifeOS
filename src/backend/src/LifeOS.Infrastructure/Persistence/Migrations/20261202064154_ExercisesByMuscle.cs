using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExercisesByMuscle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AtGym",
                schema: "sports",
                table: "exercises",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AtHome",
                schema: "sports",
                table: "exercises",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Contraction",
                schema: "sports",
                table: "exercises",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EasierExerciseId",
                schema: "sports",
                table: "exercises",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "Equipment",
                schema: "sports",
                table: "exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<Guid>(
                name: "HarderExerciseId",
                schema: "sports",
                table: "exercises",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HomeAlternative",
                schema: "sports",
                table: "exercises",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Indications",
                schema: "sports",
                table: "exercises",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "sports",
                table: "exercises",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Level",
                schema: "sports",
                table: "exercises",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Precautions",
                schema: "sports",
                table: "exercises",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "PrimaryMuscles",
                schema: "sports",
                table: "exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<List<string>>(
                name: "SecondaryMuscles",
                schema: "sports",
                table: "exercises",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.CreateTable(
                name: "exercise_photos",
                schema: "sports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ImagePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Caption = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    ExerciseId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exercise_photos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_exercise_photos_exercises_ExerciseId",
                        column: x => x.ExerciseId,
                        principalSchema: "sports",
                        principalTable: "exercises",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // The single photo of an exercise becomes the first of its gallery (ADR 0028), file kept as is.
            migrationBuilder.Sql("""
                INSERT INTO sports.exercise_photos ("Id", "ImagePath", "ImageContentType", "Caption", "Position", "ExerciseId")
                SELECT gen_random_uuid(), "ImagePath", "ImageContentType", NULL, 0, "Id"
                FROM sports.exercises WHERE "ImagePath" IS NOT NULL AND "ImageContentType" IS NOT NULL;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_image",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "ImagePath",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "ImageContentType",
                schema: "sports",
                table: "exercises");

            migrationBuilder.AddColumn<string>(
                name: "VideoUrl",
                schema: "sports",
                table: "exercises",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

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

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises",
                sql: "\"Kind\" IS NULL OR \"Kind\" IN ('strength', 'core', 'mobility', 'stretch')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_level",
                schema: "sports",
                table: "exercises",
                sql: "\"Level\" IS NULL OR \"Level\" IN ('beginner', 'intermediate', 'advanced')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_variants",
                schema: "sports",
                table: "exercises",
                sql: "\"EasierExerciseId\" IS NULL OR \"HarderExerciseId\" IS NULL OR \"EasierExerciseId\" <> \"HarderExerciseId\"");

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_where",
                schema: "sports",
                table: "exercises",
                sql: "\"AtHome\" OR \"AtGym\"");

            migrationBuilder.CreateIndex(
                name: "IX_exercise_photos_ExerciseId_Position",
                schema: "sports",
                table: "exercise_photos",
                columns: new[] { "ExerciseId", "Position" });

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropForeignKey(
                name: "FK_exercises_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropTable(
                name: "exercise_photos",
                schema: "sports");

            migrationBuilder.DropIndex(
                name: "IX_exercises_EasierExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropIndex(
                name: "IX_exercises_HarderExerciseId_HouseholdId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_kind",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_level",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_variants",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropCheckConstraint(
                name: "ck_exercise_where",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "AtGym",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "AtHome",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Contraction",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "EasierExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Equipment",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "HarderExerciseId",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "HomeAlternative",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Indications",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Level",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "Precautions",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "PrimaryMuscles",
                schema: "sports",
                table: "exercises");

            migrationBuilder.DropColumn(
                name: "SecondaryMuscles",
                schema: "sports",
                table: "exercises");

            migrationBuilder.RenameColumn(
                name: "VideoUrl",
                schema: "sports",
                table: "exercises",
                newName: "ImagePath");

            migrationBuilder.AddColumn<string>(
                name: "ImageContentType",
                schema: "sports",
                table: "exercises",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_exercise_image",
                schema: "sports",
                table: "exercises",
                sql: "(\"ImagePath\" IS NULL) = (\"ImageContentType\" IS NULL)");
        }
    }
}
