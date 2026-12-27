using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddItemizedParts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UnitsEach",
                table: "ProjectLines",
                type: "integer",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<int>(
                name: "PackSize",
                table: "Parts",
                type: "integer",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                table: "Parts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "UnitsEach",
                table: "AssemblySteps",
                type: "integer",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<int>(
                name: "UnitsEach",
                table: "AssemblyPlacements",
                type: "integer",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parts_PackSize",
                table: "Parts",
                sql: "\"PackSize\" >= 1"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "CK_Parts_PackSize", table: "Parts");

            migrationBuilder.DropColumn(name: "UnitsEach", table: "ProjectLines");

            migrationBuilder.DropColumn(name: "PackSize", table: "Parts");

            migrationBuilder.DropColumn(name: "Unit", table: "Parts");

            migrationBuilder.DropColumn(name: "UnitsEach", table: "AssemblySteps");

            migrationBuilder.DropColumn(name: "UnitsEach", table: "AssemblyPlacements");
        }
    }
}
