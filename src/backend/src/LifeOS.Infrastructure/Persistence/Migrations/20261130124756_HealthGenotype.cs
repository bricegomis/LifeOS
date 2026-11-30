using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HealthGenotype : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "genetic_variants",
                schema: "health",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rsid = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Gene = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Group = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    WatchAllele = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                    Genotype = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    About = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Means = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Todo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    marker_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_genetic_variants", x => x.Id);
                    table.CheckConstraint("ck_genetic_variant_watch", "\"WatchAllele\" IS NULL OR \"WatchAllele\" IN ('A', 'C', 'G', 'T')");
                    table.ForeignKey(
                        name: "FK_genetic_variants_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_genetic_variants_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_genetic_variants_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "households",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "genotype_sources",
                schema: "health",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChosenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_genotype_sources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_genotype_sources_documents_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "health",
                        principalTable: "documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_genotype_sources_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_genotype_sources_member_profiles_MemberProfileId_HouseholdId",
                        columns: x => new { x.MemberProfileId, x.HouseholdId },
                        principalSchema: "households",
                        principalTable: "member_profiles",
                        principalColumns: new[] { "Id", "HouseholdId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_genotype_sources_users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalSchema: "households",
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_genetic_variants_HouseholdId_OwnerUserId",
                schema: "health",
                table: "genetic_variants",
                columns: new[] { "HouseholdId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_genetic_variants_HouseholdId_OwnerUserId_Rsid",
                schema: "health",
                table: "genetic_variants",
                columns: new[] { "HouseholdId", "OwnerUserId", "Rsid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_genetic_variants_MemberProfileId_HouseholdId",
                schema: "health",
                table: "genetic_variants",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_genetic_variants_OwnerUserId",
                schema: "health",
                table: "genetic_variants",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_genotype_sources_DocumentId",
                schema: "health",
                table: "genotype_sources",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_genotype_sources_HouseholdId_OwnerUserId",
                schema: "health",
                table: "genotype_sources",
                columns: new[] { "HouseholdId", "OwnerUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_genotype_sources_MemberProfileId_HouseholdId",
                schema: "health",
                table: "genotype_sources",
                columns: new[] { "MemberProfileId", "HouseholdId" });

            migrationBuilder.CreateIndex(
                name: "IX_genotype_sources_OwnerUserId",
                schema: "health",
                table: "genotype_sources",
                column: "OwnerUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "genetic_variants",
                schema: "health");

            migrationBuilder.DropTable(
                name: "genotype_sources",
                schema: "health");
        }
    }
}
