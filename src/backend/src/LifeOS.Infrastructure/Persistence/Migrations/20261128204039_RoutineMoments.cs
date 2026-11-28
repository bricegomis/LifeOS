using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifeOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RoutineMoments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Moment",
                schema: "tasks",
                table: "routines",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Moment",
                schema: "sports",
                table: "routines",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_task_routine_moment",
                schema: "tasks",
                table: "routines",
                sql: "\"Moment\" IS NULL OR \"Moment\" IN ('matin', 'midi', 'soir')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_routine_moment",
                schema: "sports",
                table: "routines",
                sql: "\"Moment\" IS NULL OR \"Moment\" IN ('matin', 'midi', 'soir')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_task_routine_moment",
                schema: "tasks",
                table: "routines");

            migrationBuilder.DropCheckConstraint(
                name: "ck_routine_moment",
                schema: "sports",
                table: "routines");

            migrationBuilder.DropColumn(
                name: "Moment",
                schema: "tasks",
                table: "routines");

            migrationBuilder.DropColumn(
                name: "Moment",
                schema: "sports",
                table: "routines");
        }
    }
}
