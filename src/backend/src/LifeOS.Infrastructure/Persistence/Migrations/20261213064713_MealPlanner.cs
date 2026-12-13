using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MealPlanner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "planning");

            migrationBuilder.CreateTable(
                name: "meal_contents",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meal_contents", x => x.Id);
                    table.UniqueConstraint("AK_meal_contents_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.ForeignKey(
                        name: "FK_meal_contents_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "planner_rules",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_planner_rules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_planner_rules_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "proposals",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Explanation = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposals", x => x.Id);
                    table.UniqueConstraint("AK_proposals_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.ForeignKey(
                        name: "FK_proposals_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "meal_elements",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    RecipeId = table.Column<Guid>(type: "uuid", nullable: true),
                    FoodItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    Text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Ready = table.Column<bool>(type: "boolean", nullable: false),
                    ReadyNote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    SnapshotName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    SnapshotServings = table.Column<int>(type: "integer", nullable: true),
                    SnapshotIngredients = table.Column<string>(type: "jsonb", nullable: false),
                    ContentId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meal_elements", x => x.Id);
                    table.CheckConstraint("ck_meal_element_kind", "(\"Kind\" = 'recipe' AND \"RecipeId\" IS NOT NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'food' AND \"FoodItemId\" IS NOT NULL AND \"RecipeId\" IS NULL) OR (\"Kind\" = 'text' AND \"Text\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'choose' AND \"Role\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_meal_elements_foods_FoodItemId_HouseholdId",
                        columns: x => new { x.FoodItemId, x.HouseholdId },
                        principalSchema: "food",
                        principalTable: "foods",
                        principalColumns: new[] { "id", "household_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_meal_elements_meal_contents_ContentId",
                        column: x => x.ContentId,
                        principalSchema: "food",
                        principalTable: "meal_contents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_meal_elements_recipes_RecipeId_HouseholdId",
                        columns: x => new { x.RecipeId, x.HouseholdId },
                        principalSchema: "food",
                        principalTable: "recipes",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "meals",
                schema: "planning",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Moment = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Start = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    Place = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ProfileIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    Nothing = table.Column<bool>(type: "boolean", nullable: false),
                    NothingNote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ContentId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: true),
                    Decision = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    RefuseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meals", x => x.Id);
                    table.CheckConstraint("ck_planned_meal_content", "NOT (\"Nothing\" AND \"ContentId\" IS NOT NULL)");
                    table.CheckConstraint("ck_planned_meal_decision", "(\"ProposalId\" IS NULL AND \"Decision\" IS NULL) OR (\"ProposalId\" IS NOT NULL AND \"Decision\" IN ('pending', 'accepted', 'refused', 'expired'))");
                    table.CheckConstraint("ck_planned_meal_hours", "\"Start\" >= TIME '06:00' AND \"DurationMinutes\" >= 15 AND EXTRACT(EPOCH FROM \"Start\") / 60 + \"DurationMinutes\" <= 1260");
                    table.CheckConstraint("ck_planned_meal_moment", "\"Moment\" IN ('breakfast', 'lunch', 'dinner')");
                    table.CheckConstraint("ck_planned_meal_place", "\"Place\" IN ('home', 'work', 'away')");
                    table.ForeignKey(
                        name: "FK_meals_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_meals_proposals_ProposalId_HouseholdId",
                        columns: x => new { x.ProposalId, x.HouseholdId },
                        principalSchema: "planning",
                        principalTable: "proposals",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_meal_contents_HouseholdId",
                schema: "food",
                table: "meal_contents",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_elements_ContentId",
                schema: "food",
                table: "meal_elements",
                column: "ContentId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_elements_FoodItemId",
                schema: "food",
                table: "meal_elements",
                column: "FoodItemId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_elements_FoodItemId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                columns: new[] { "FoodItemId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_meal_elements_RecipeId",
                schema: "food",
                table: "meal_elements",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_elements_RecipeId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                columns: new[] { "RecipeId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_meals_HouseholdId_Date",
                schema: "planning",
                table: "meals",
                columns: new[] { "HouseholdId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_meals_ProposalId",
                schema: "planning",
                table: "meals",
                column: "ProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_meals_ProposalId_HouseholdId",
                schema: "planning",
                table: "meals",
                columns: new[] { "ProposalId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_planner_rules_HouseholdId",
                schema: "planning",
                table: "planner_rules",
                column: "HouseholdId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_proposals_HouseholdId_CreatedAt",
                schema: "planning",
                table: "proposals",
                columns: new[] { "HouseholdId", "CreatedAt" });

            // At most one meal in the plan per day and moment (ADR 0035). Deferred to the end of the transaction so a swap of two
            // meals is saved in one go; a proposed meal waiting, refused or expired does not take the moment.
            migrationBuilder.Sql("""
                ALTER TABLE planning.meals ADD CONSTRAINT ex_planned_meal_moment
                EXCLUDE USING btree ("HouseholdId" WITH =, "Date" WITH =, "Moment" WITH =)
                WHERE ("Decision" IS NULL OR "Decision" = 'accepted')
                DEFERRABLE INITIALLY DEFERRED;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "meal_elements",
                schema: "food");

            migrationBuilder.DropTable(
                name: "meals",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "planner_rules",
                schema: "planning");

            migrationBuilder.DropTable(
                name: "meal_contents",
                schema: "food");

            migrationBuilder.DropTable(
                name: "proposals",
                schema: "planning");
        }
    }
}
