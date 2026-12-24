using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSubstitutes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SubstituteGroupId",
                table: "Parts",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PartId",
                table: "AssemblyPlacements",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "SubstituteGroups",
                columns: table => new { Id = table.Column<Guid>(type: "uuid", nullable: false) },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubstituteGroups", x => x.Id);
                }
            );

            // Until now, a step used the same part on every board.
            migrationBuilder.Sql(
                """
                UPDATE "AssemblyPlacements" p SET "PartId" = s."PartId"
                FROM "AssemblySteps" s WHERE s."Id" = p."StepId"
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_Parts_SubstituteGroupId",
                table: "Parts",
                column: "SubstituteGroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyPlacements_PartId",
                table: "AssemblyPlacements",
                column: "PartId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_AssemblyPlacements_Parts_PartId",
                table: "AssemblyPlacements",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Parts_SubstituteGroups_SubstituteGroupId",
                table: "Parts",
                column: "SubstituteGroupId",
                principalTable: "SubstituteGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AssemblyPlacements_Parts_PartId",
                table: "AssemblyPlacements"
            );

            migrationBuilder.DropForeignKey(
                name: "FK_Parts_SubstituteGroups_SubstituteGroupId",
                table: "Parts"
            );

            migrationBuilder.DropTable(name: "SubstituteGroups");

            migrationBuilder.DropIndex(name: "IX_Parts_SubstituteGroupId", table: "Parts");

            migrationBuilder.DropIndex(
                name: "IX_AssemblyPlacements_PartId",
                table: "AssemblyPlacements"
            );

            migrationBuilder.DropColumn(name: "SubstituteGroupId", table: "Parts");

            migrationBuilder.DropColumn(name: "PartId", table: "AssemblyPlacements");
        }
    }
}
