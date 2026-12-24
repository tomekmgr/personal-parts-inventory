using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAssemblyDrawings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AssemblyDrawings",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<string>(type: "text", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyDrawings", x => x.RunId);
                    table.ForeignKey(
                        name: "FK_AssemblyDrawings_AssemblyRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "AssemblyRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AssemblyDrawings");
        }
    }
}
