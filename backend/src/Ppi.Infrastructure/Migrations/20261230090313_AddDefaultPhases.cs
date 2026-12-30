using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDefaultPhases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Phases",
                table: "Projects",
                type: "jsonb",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "PhaseSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Phases = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhaseSettings", x => x.Id);
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PhaseSettings");

            migrationBuilder.DropColumn(name: "Phases", table: "Projects");
        }
    }
}
