using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SaleId",
                table: "FinishedBoards",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "Sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectName = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SoldOn = table.Column<DateOnly>(type: "date", nullable: false),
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
                    Fee = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                    Note = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sales_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FinishedBoards_SaleId",
                table: "FinishedBoards",
                column: "SaleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Sales_ProjectId",
                table: "Sales",
                column: "ProjectId"
            );

            migrationBuilder.CreateIndex(name: "IX_Sales_SoldOn", table: "Sales", column: "SoldOn");

            migrationBuilder.AddForeignKey(
                name: "FK_FinishedBoards_Sales_SaleId",
                table: "FinishedBoards",
                column: "SaleId",
                principalTable: "Sales",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinishedBoards_Sales_SaleId",
                table: "FinishedBoards"
            );

            migrationBuilder.DropTable(name: "Sales");

            migrationBuilder.DropIndex(name: "IX_FinishedBoards_SaleId", table: "FinishedBoards");

            migrationBuilder.DropColumn(name: "SaleId", table: "FinishedBoards");
        }
    }
}
