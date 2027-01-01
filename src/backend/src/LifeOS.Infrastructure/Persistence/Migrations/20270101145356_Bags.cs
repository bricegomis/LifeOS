using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Bags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bags",
                schema: "tasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseholdId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Icon = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PrintedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PrintedContent = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bags", x => x.Id);
                    table.CheckConstraint("ck_bag_printed", "(\"PrintedAt\" IS NULL) = (\"PrintedContent\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_bags_households_HouseholdId",
                        column: x => x.HouseholdId,
                        principalSchema: "households",
                        principalTable: "households",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "bag_items",
                schema: "tasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsOptional = table.Column<bool>(type: "boolean", nullable: false),
                    IsPacked = table.Column<bool>(type: "boolean", nullable: false),
                    BagId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bag_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bag_items_bags_BagId",
                        column: x => x.BagId,
                        principalSchema: "tasks",
                        principalTable: "bags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_bag_items_BagId_Position",
                schema: "tasks",
                table: "bag_items",
                columns: new[] { "BagId", "Position" });

            migrationBuilder.CreateIndex(
                name: "IX_bags_HouseholdId",
                schema: "tasks",
                table: "bags",
                column: "HouseholdId");

            // The user's first three bags (ADR 0051), once, for the households that exist.
            migrationBuilder.Sql("""
                INSERT INTO tasks.bags ("Id", "HouseholdId", "Name", "Icon", "Color", "CreatedAt", "UpdatedAt")
                SELECT gen_random_uuid(), h."Id", b.name, b.icon, b.color, now(), now()
                FROM households.households h CROSS JOIN (VALUES
                    ('Sac de piscine', 'pool', 'blue'),
                    ('Sac de sport', 'fitness_center', 'orange'),
                    ('Sac de travail', 'work', 'green')) AS b(name, icon, color);
                INSERT INTO tasks.bag_items ("Id", "BagId", "Position", "Label", "IsOptional", "IsPacked")
                SELECT gen_random_uuid(), b."Id", i.position, i.label, i.optional, false
                FROM tasks.bags b JOIN (VALUES
                    ('Sac de piscine', 0, 'Maillot de bain', false), ('Sac de piscine', 1, 'Bonnet', false), ('Sac de piscine', 2, 'Lunettes', false), ('Sac de piscine', 3, 'Serviette', false), ('Sac de piscine', 4, 'Gel douche', false), ('Sac de piscine', 5, 'Jeton de casier', false), ('Sac de piscine', 6, 'Affaires propres (rechange)', false), ('Sac de piscine', 7, 'Sac pour le linge sale', false),
                    ('Sac de sport', 0, 'Chaussures', false), ('Sac de sport', 1, 'Serviette', false), ('Sac de sport', 2, 'Gel douche', false), ('Sac de sport', 3, 'Caleçon propre', false), ('Sac de sport', 4, 'Chaussettes propres', false), ('Sac de sport', 5, 'T-shirt propre', false),
                    ('Sac de travail', 0, 'Ordinateur', false), ('Sac de travail', 1, 'Repas du midi', false), ('Sac de travail', 2, 'Caleçon de rechange', false), ('Sac de travail', 3, 'Chaussettes de rechange', false), ('Sac de travail', 4, 'T-shirt de rechange', false), ('Sac de travail', 5, 'Serviette', false), ('Sac de travail', 6, 'Chaussures de sport', true), ('Sac de travail', 7, 'T-shirt de sport', true)) AS i(bag, position, label, optional) ON i.bag = b."Name";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bag_items",
                schema: "tasks");

            migrationBuilder.DropTable(
                name: "bags",
                schema: "tasks");
        }
    }
}
