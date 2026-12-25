using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AverageCost",
                table: "Parts",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "CostCurrency",
                table: "Parts",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "CostIsEstimated",
                table: "Parts",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "CostIsEstimated",
                table: "AssemblyPlacements",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "AssemblyPlacements",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true
            );

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "AssemblyPlacements",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true
            );

            // Boards that were built before now get the estimate that stock without a price gets too.
            migrationBuilder.Sql(
                """
                UPDATE "AssemblyPlacements" p
                SET "UnitCost" = v."UnitPrice", "Currency" = v."Currency", "CostIsEstimated" = TRUE
                FROM (
                    SELECT DISTINCT ON ("PartId") "PartId", "UnitPrice", "Currency"
                    FROM "PartVendors" WHERE "UnitPrice" IS NOT NULL
                    ORDER BY "PartId", "Position"
                ) v
                WHERE v."PartId" = p."PartId"
                """
            );

            migrationBuilder.CreateTable(
                name: "Purchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    AddedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Purchases", x => x.Id);
                    table.CheckConstraint("CK_Purchases_Quantity", "\"Quantity\" >= 1");
                    table.ForeignKey(
                        name: "FK_Purchases_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_PartId",
                table: "Purchases",
                column: "PartId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Purchases");

            migrationBuilder.DropColumn(name: "AverageCost", table: "Parts");

            migrationBuilder.DropColumn(name: "CostCurrency", table: "Parts");

            migrationBuilder.DropColumn(name: "CostIsEstimated", table: "Parts");

            migrationBuilder.DropColumn(name: "CostIsEstimated", table: "AssemblyPlacements");

            migrationBuilder.DropColumn(name: "Currency", table: "AssemblyPlacements");

            migrationBuilder.DropColumn(name: "UnitCost", table: "AssemblyPlacements");
        }
    }
}
