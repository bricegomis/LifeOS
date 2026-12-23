using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MealDishes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_meal_elements_recipes_RecipeId_HouseholdId",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meal_element_kind",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.AddColumn<decimal>(
                name: "Share",
                schema: "food",
                table: "meal_elements",
                type: "numeric(5,4)",
                precision: 5,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "meal_dishes",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecipeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Ingredients = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meal_dishes", x => x.Id);
                    table.UniqueConstraint("AK_meal_dishes_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.ForeignKey(
                        name: "FK_meal_dishes_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_meal_dishes_recipes_RecipeId_HouseholdId",
                        columns: x => new { x.RecipeId, x.HouseholdId },
                        principalSchema: "food",
                        principalTable: "recipes",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Every planned recipe becomes a dish of its own with the element's id: its snapshot, and the share its portions made of the
            // yield. More portions than the yield is a bigger dish, eaten whole. A recipe without portions has no share.
            migrationBuilder.Sql("""
                INSERT INTO food.meal_dishes ("Id", "HouseholdId", "Name", "RecipeId", "Ingredients", "CreatedAt", "UpdatedAt")
                SELECT e."Id", e."HouseholdId", left(coalesce(nullif(e."SnapshotName", ''), 'Plat'), 200), e."RecipeId",
                    CASE WHEN e."Quantity" > e."SnapshotServings" AND e."SnapshotServings" > 0 AND jsonb_array_length(e."SnapshotIngredients") > 0
                        THEN (SELECT jsonb_agg(jsonb_set(i.item, '{quantity}', to_jsonb(round((i.item->>'quantity')::numeric * e."Quantity" / e."SnapshotServings", 3))) ORDER BY i.rank)
                            FROM jsonb_array_elements(e."SnapshotIngredients") WITH ORDINALITY AS i(item, rank))
                        ELSE e."SnapshotIngredients" END,
                    c."CreatedAt", c."CreatedAt"
                FROM food.meal_elements e JOIN food.meal_contents c ON c."Id" = e."ContentId"
                WHERE e."Kind" = 'recipe';
                """);

            migrationBuilder.RenameColumn(
                name: "RecipeId",
                schema: "food",
                table: "meal_elements",
                newName: "DishId");

            migrationBuilder.RenameIndex(
                name: "IX_meal_elements_RecipeId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                newName: "IX_meal_elements_DishId_HouseholdId");

            migrationBuilder.RenameIndex(
                name: "IX_meal_elements_RecipeId",
                schema: "food",
                table: "meal_elements",
                newName: "IX_meal_elements_DishId");

            migrationBuilder.Sql("""
                UPDATE food.meal_elements SET "Kind" = 'dish', "DishId" = "Id",
                    "Share" = CASE WHEN "Quantity" > 0 AND "SnapshotServings" > 0 THEN greatest(0.0001, least(1, round("Quantity" / "SnapshotServings", 4))) END,
                    "Quantity" = NULL, "Unit" = NULL
                WHERE "Kind" = 'recipe';
                """);

            migrationBuilder.DropColumn(
                name: "Servings",
                schema: "food",
                table: "recipes");

            migrationBuilder.DropColumn(
                name: "SnapshotIngredients",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "SnapshotServings",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meal_element_kind",
                schema: "food",
                table: "meal_elements",
                sql: "(\"Kind\" = 'dish' AND \"DishId\" IS NOT NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'food' AND \"FoodItemId\" IS NOT NULL AND \"DishId\" IS NULL) OR (\"Kind\" = 'text' AND \"Text\" IS NOT NULL AND \"DishId\" IS NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'choose' AND \"Role\" IS NOT NULL AND \"DishId\" IS NULL AND \"FoodItemId\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_meal_element_share",
                schema: "food",
                table: "meal_elements",
                sql: "\"Share\" IS NULL OR (\"Kind\" = 'dish' AND \"Share\" > 0 AND \"Share\" <= 1)");

            migrationBuilder.CreateIndex(
                name: "IX_meal_dishes_HouseholdId",
                schema: "food",
                table: "meal_dishes",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_dishes_RecipeId",
                schema: "food",
                table: "meal_dishes",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_meal_dishes_RecipeId_HouseholdId",
                schema: "food",
                table: "meal_dishes",
                columns: new[] { "RecipeId", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_meal_elements_meal_dishes_DishId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                columns: new[] { "DishId", "HouseholdId" },
                principalSchema: "food",
                principalTable: "meal_dishes",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_meal_elements_meal_dishes_DishId_HouseholdId",
                schema: "food",
                table: "meal_elements");

            // The former model cannot hold a dish: its name stays, as a free text.
            migrationBuilder.DropCheckConstraint(
                name: "ck_meal_element_kind",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.Sql("""
                UPDATE food.meal_elements e SET "Kind" = 'text', "Text" = d."Name", "DishId" = NULL, "Share" = NULL
                FROM food.meal_dishes d WHERE d."Id" = e."DishId";
                """);

            migrationBuilder.DropTable(
                name: "meal_dishes",
                schema: "food");

            migrationBuilder.DropCheckConstraint(
                name: "ck_meal_element_share",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.DropColumn(
                name: "Share",
                schema: "food",
                table: "meal_elements");

            migrationBuilder.RenameColumn(
                name: "DishId",
                schema: "food",
                table: "meal_elements",
                newName: "RecipeId");

            migrationBuilder.RenameIndex(
                name: "IX_meal_elements_DishId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                newName: "IX_meal_elements_RecipeId_HouseholdId");

            migrationBuilder.RenameIndex(
                name: "IX_meal_elements_DishId",
                schema: "food",
                table: "meal_elements",
                newName: "IX_meal_elements_RecipeId");

            migrationBuilder.AddColumn<int>(
                name: "Servings",
                schema: "food",
                table: "recipes",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "SnapshotIngredients",
                schema: "food",
                table: "meal_elements",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "SnapshotServings",
                schema: "food",
                table: "meal_elements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_meal_element_kind",
                schema: "food",
                table: "meal_elements",
                sql: "(\"Kind\" = 'recipe' AND \"RecipeId\" IS NOT NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'food' AND \"FoodItemId\" IS NOT NULL AND \"RecipeId\" IS NULL) OR (\"Kind\" = 'text' AND \"Text\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL) OR (\"Kind\" = 'choose' AND \"Role\" IS NOT NULL AND \"RecipeId\" IS NULL AND \"FoodItemId\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_meal_elements_recipes_RecipeId_HouseholdId",
                schema: "food",
                table: "meal_elements",
                columns: new[] { "RecipeId", "HouseholdId" },
                principalSchema: "food",
                principalTable: "recipes",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
