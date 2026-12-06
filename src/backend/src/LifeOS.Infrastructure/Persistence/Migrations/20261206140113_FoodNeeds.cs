using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FoodNeeds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kitchen_equipment",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Has = table.Column<bool>(type: "boolean", nullable: false),
                    Detail = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kitchen_equipment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_kitchen_equipment_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "need_rules",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Level = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Detail = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Step = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    StepSince = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_need_rules", x => x.Id);
                    table.UniqueConstraint("AK_need_rules_Id_HouseholdId", x => new { x.Id, x.HouseholdId });
                    table.CheckConstraint("ck_need_rule_level", "\"Level\" IN ('avoid', 'limit', 'reintroduce')");
                    table.CheckConstraint("ck_need_rule_step", "\"Level\" <> 'reintroduce' OR \"Step\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_need_rules_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_need_rules_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "needs_notes",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_needs_notes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_needs_notes_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_needs_notes_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "need_entries",
                schema: "food",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    FoodItemId = table.Column<Guid>(type: "uuid", nullable: true),
                    What = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Portion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Verdict = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FromStep = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ToStep = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RuleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_need_entries", x => x.Id);
                    table.CheckConstraint("ck_need_entry_kind", "\"Kind\" IN ('trial', 'step')");
                    table.CheckConstraint("ck_need_entry_step", "\"Kind\" <> 'step' OR \"ToStep\" IS NOT NULL");
                    table.CheckConstraint("ck_need_entry_trial", "\"Kind\" <> 'trial' OR (\"Verdict\" IN ('good', 'mild', 'bad') AND (\"FoodItemId\" IS NOT NULL OR \"What\" IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_need_entries_foods_FoodItemId_HouseholdId",
                        columns: x => new { x.FoodItemId, x.HouseholdId },
                        principalSchema: "food",
                        principalTable: "foods",
                        principalColumns: new[] { "id", "household_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_need_entries_need_rules_RuleId",
                        column: x => x.RuleId,
                        principalSchema: "food",
                        principalTable: "need_rules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_kitchen_equipment_HouseholdId_Name",
                schema: "food",
                table: "kitchen_equipment",
                columns: new[] { "HouseholdId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_need_entries_FoodItemId",
                schema: "food",
                table: "need_entries",
                column: "FoodItemId");

            migrationBuilder.CreateIndex(
                name: "IX_need_entries_FoodItemId_HouseholdId",
                schema: "food",
                table: "need_entries",
                columns: new[] { "FoodItemId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_need_entries_RuleId",
                schema: "food",
                table: "need_entries",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_need_rules_HouseholdId",
                schema: "food",
                table: "need_rules",
                column: "HouseholdId");

            migrationBuilder.CreateIndex(
                name: "IX_need_rules_MemberProfileId_HouseholdId",
                schema: "food",
                table: "need_rules",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_need_rules_MemberProfileId_Subject",
                schema: "food",
                table: "need_rules",
                columns: new[] { "MemberProfileId", "Subject" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_needs_notes_household_habits",
                schema: "food",
                table: "needs_notes",
                column: "HouseholdId",
                unique: true,
                filter: "\"MemberProfileId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_needs_notes_MemberProfileId",
                schema: "food",
                table: "needs_notes",
                column: "MemberProfileId",
                unique: true,
                filter: "\"MemberProfileId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_needs_notes_MemberProfileId_HouseholdId",
                schema: "food",
                table: "needs_notes",
                columns: new[] { "MemberProfileId", "HouseholdId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "kitchen_equipment",
                schema: "food");

            migrationBuilder.DropTable(
                name: "need_entries",
                schema: "food");

            migrationBuilder.DropTable(
                name: "needs_notes",
                schema: "food");

            migrationBuilder.DropTable(
                name: "need_rules",
                schema: "food");
        }
    }
}
