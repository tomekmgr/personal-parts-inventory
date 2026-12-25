using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceLines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InvoiceLine",
                table: "ReceivedBags",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ReceivedBags_InvoiceLine",
                table: "ReceivedBags",
                column: "InvoiceLine",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_ReceivedBags_InvoiceLine", table: "ReceivedBags");

            migrationBuilder.DropColumn(name: "InvoiceLine", table: "ReceivedBags");
        }
    }
}
