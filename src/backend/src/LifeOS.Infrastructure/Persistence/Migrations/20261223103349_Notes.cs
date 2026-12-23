using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Notes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "notes");

            migrationBuilder.CreateTable(
                name: "pages",
                schema: "notes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    Icon = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    IsFavorite = table.Column<bool>(type: "boolean", nullable: false),
                    IsInbox = table.Column<bool>(type: "boolean", nullable: false),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    WantsLinkTitle = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Search = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pages", x => x.Id);
                    table.UniqueConstraint("AK_pages_Id_OwnerUserId", x => new { x.Id, x.OwnerUserId });
                    table.ForeignKey(
                        name: "FK_notes_pages_project",
                        columns: x => new { x.ProjectId, x.HouseholdId },
                        principalSchema: "tasks",
                        principalTable: "projects",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pages_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_pages_pages_ParentId_OwnerUserId",
                        columns: x => new { x.ParentId, x.OwnerUserId },
                        principalSchema: "notes",
                        principalTable: "pages",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pages_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "households",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "links",
                schema: "notes",
                columns: table => new
                {
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    TitleKey = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_links", x => new { x.SourceId, x.Position });
                    table.ForeignKey(
                        name: "FK_links_pages_SourceId_OwnerUserId",
                        columns: x => new { x.SourceId, x.OwnerUserId },
                        principalSchema: "notes",
                        principalTable: "pages",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_links_pages_TargetId_OwnerUserId",
                        columns: x => new { x.TargetId, x.OwnerUserId },
                        principalSchema: "notes",
                        principalTable: "pages",
                        principalColumns: new[] { "Id", "OwnerUserId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_links_OwnerUserId_TitleKey",
                schema: "notes",
                table: "links",
                columns: new[] { "OwnerUserId", "TitleKey" });

            migrationBuilder.CreateIndex(
                name: "IX_links_SourceId_OwnerUserId",
                schema: "notes",
                table: "links",
                columns: new[] { "SourceId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_links_TargetId_OwnerUserId",
                schema: "notes",
                table: "links",
                columns: new[] { "TargetId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_pages_HouseholdId_OwnerUserId",
                schema: "notes",
                table: "pages",
                columns: new[] { "HouseholdId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_pages_OwnerUserId",
                schema: "notes",
                table: "pages",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_pages_ParentId_OwnerUserId",
                schema: "notes",
                table: "pages",
                columns: new[] { "ParentId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_pages_ProjectId_HouseholdId",
                schema: "notes",
                table: "pages",
                columns: new[] { "ProjectId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_pages_WantsLinkTitle",
                schema: "notes",
                table: "pages",
                column: "WantsLinkTitle",
                filter: "\"WantsLinkTitle\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "links",
                schema: "notes");

            migrationBuilder.DropTable(
                name: "pages",
                schema: "notes");
        }
    }
}
