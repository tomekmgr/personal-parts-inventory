using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSpending : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_Purchases_Parts_PartId", table: "Purchases");

            migrationBuilder.AlterColumn<Guid>(
                name: "PartId",
                table: "Purchases",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid"
            );

            migrationBuilder.AddColumn<DateOnly>(
                name: "BoughtOn",
                table: "Purchases",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1)
            );

            migrationBuilder.AddColumn<string>(
                name: "InvoiceLine",
                table: "Purchases",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "PaidQuantity",
                table: "Purchases",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<string>(
                name: "PartName",
                table: "Purchases",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            // Until now, only the day on which the pieces were added to the stock is known.
            migrationBuilder.Sql(
                """
                UPDATE "Purchases" SET
                    "BoughtOn" = ("AddedAt" AT TIME ZONE 'UTC')::date,
                    "PaidQuantity" = "Quantity",
                    "PartName" = (SELECT "Name" FROM "Parts" WHERE "Parts"."Id" = "PartId");
                """
            );
            // Importing an invoice saved a purchase and a bag at the same time. If they had several items
            // with as many pieces of one part, each purchase gets another one of these items.
            migrationBuilder.Sql(
                """
                UPDATE "Purchases" SET "InvoiceLine" = bag."InvoiceLine"
                FROM (
                    SELECT "Id", "PartId", "AddedAt", "Quantity",
                        row_number() OVER (PARTITION BY "PartId", "AddedAt", "Quantity" ORDER BY "Id") AS number
                    FROM "Purchases"
                ) AS purchase
                JOIN (
                    SELECT "InvoiceLine", "PartId", "ReceivedAt", "Quantity",
                        row_number() OVER (PARTITION BY "PartId", "ReceivedAt", "Quantity" ORDER BY "Id") AS number
                    FROM "ReceivedBags"
                    WHERE "InvoiceLine" IS NOT NULL
                ) AS bag
                    ON bag."PartId" = purchase."PartId"
                    AND bag."ReceivedAt" = purchase."AddedAt"
                    AND bag."Quantity" = purchase."Quantity"
                    AND bag.number = purchase.number
                WHERE "Purchases"."Id" = purchase."Id";
                """
            );

            migrationBuilder.CreateTable(
                name: "Expenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Amount = table.Column<decimal>(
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
                    InvoiceLine = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Expenses", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_BoughtOn",
                table: "Purchases",
                column: "BoughtOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Purchases_InvoiceLine",
                table: "Purchases",
                column: "InvoiceLine"
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Purchases_PaidQuantity",
                table: "Purchases",
                sql: "\"PaidQuantity\" >= \"Quantity\""
            );

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_Date",
                table: "Expenses",
                column: "Date"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Expenses_InvoiceLine",
                table: "Expenses",
                column: "InvoiceLine",
                unique: true
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Parts_PartId",
                table: "Purchases",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_Purchases_Parts_PartId", table: "Purchases");

            migrationBuilder.DropTable(name: "Expenses");

            migrationBuilder.DropIndex(name: "IX_Purchases_BoughtOn", table: "Purchases");

            migrationBuilder.DropIndex(name: "IX_Purchases_InvoiceLine", table: "Purchases");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Purchases_PaidQuantity",
                table: "Purchases"
            );

            migrationBuilder.DropColumn(name: "BoughtOn", table: "Purchases");

            migrationBuilder.DropColumn(name: "InvoiceLine", table: "Purchases");

            migrationBuilder.DropColumn(name: "PaidQuantity", table: "Purchases");

            migrationBuilder.DropColumn(name: "PartName", table: "Purchases");

            // The older version can't keep a purchase without its part.
            migrationBuilder.Sql("""DELETE FROM "Purchases" WHERE "PartId" IS NULL;""");

            migrationBuilder.AlterColumn<Guid>(
                name: "PartId",
                table: "Purchases",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true
            );

            migrationBuilder.AddForeignKey(
                name: "FK_Purchases_Parts_PartId",
                table: "Purchases",
                column: "PartId",
                principalTable: "Parts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
