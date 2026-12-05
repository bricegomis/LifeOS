using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScreenViewersPerProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<Guid>>(
                name: "suggested_for",
                schema: "screen",
                table: "titles",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.CreateTable(
                name: "viewers",
                schema: "screen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Review = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ViewingId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_viewers", x => x.Id);
                    table.CheckConstraint("ck_screen_viewer_rating", "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");
                    table.ForeignKey(
                        name: "FK_viewers_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_viewers_viewings_ViewingId",
                        column: x => x.ViewingId,
                        principalSchema: "screen",
                        principalTable: "viewings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_viewers_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "viewers",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_viewers_ViewingId_MemberProfileId",
                schema: "screen",
                table: "viewers",
                columns: new[] { "ViewingId", "MemberProfileId" },
                unique: true);

            // Titles move to the household: each viewing keeps the profile its title belonged to, with its rating and
            // review; a pending suggestion is for that profile.
            migrationBuilder.Sql("""
                INSERT INTO screen.viewers ("Id", "HouseholdId", "MemberProfileId", "Rating", "Review", "ViewingId")
                SELECT gen_random_uuid(), t."HouseholdId", t."MemberProfileId", v."Rating", v."Review", v."Id"
                FROM screen.viewings v JOIN screen.titles t ON t."Id" = v."TitleId";
                UPDATE screen.titles SET suggested_for = ARRAY["MemberProfileId"] WHERE "SuggestedOn" IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_titles_member_profiles_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_screen_viewing_rating",
                schema: "screen",
                table: "viewings");

            migrationBuilder.DropIndex(
                name: "IX_titles_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "titles");

            migrationBuilder.DropColumn(
                name: "Rating",
                schema: "screen",
                table: "viewings");

            migrationBuilder.DropColumn(
                name: "Review",
                schema: "screen",
                table: "viewings");

            migrationBuilder.DropColumn(
                name: "MemberProfileId",
                schema: "screen",
                table: "titles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "viewers",
                schema: "screen");

            migrationBuilder.DropColumn(
                name: "suggested_for",
                schema: "screen",
                table: "titles");

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                schema: "screen",
                table: "viewings",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Review",
                schema: "screen",
                table: "viewings",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MemberProfileId",
                schema: "screen",
                table: "titles",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddCheckConstraint(
                name: "ck_screen_viewing_rating",
                schema: "screen",
                table: "viewings",
                sql: "\"Rating\" IS NULL OR (\"Rating\" >= 0 AND \"Rating\" <= 10)");

            migrationBuilder.CreateIndex(
                name: "IX_titles_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "titles",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.AddForeignKey(
                name: "FK_titles_member_profiles_MemberProfileId_HouseholdId",
                schema: "screen",
                table: "titles",
                columns: new[] { "MemberProfileId", "HouseholdId" },
                principalSchema: "households",
                principalTable: "member_profiles",
                principalColumns: new[] { "Id", "HouseholdId" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
