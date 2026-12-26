using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFinishedBoards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinishedBoards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectName = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RunId = table.Column<Guid>(type: "uuid", nullable: true),
                    BoardNumber = table.Column<int>(type: "integer", nullable: true),
                    FinishedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    AddedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    CostIsEstimated = table.Column<bool>(type: "boolean", nullable: false),
                    WithoutPrice = table.Column<int>(type: "integer", nullable: false),
                    LeftOn = table.Column<DateOnly>(type: "date", nullable: true),
                    LeftFor = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    LeaveNote = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinishedBoards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinishedBoards_AssemblyRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "AssemblyRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_FinishedBoards_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FinishedBoardCosts",
                columns: table => new
                {
                    Currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    BoardId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinishedBoardCosts", x => new { x.BoardId, x.Currency });
                    table.ForeignKey(
                        name: "FK_FinishedBoardCosts_FinishedBoards_BoardId",
                        column: x => x.BoardId,
                        principalTable: "FinishedBoards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_FinishedBoards_ProjectId",
                table: "FinishedBoards",
                column: "ProjectId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FinishedBoards_RunId_BoardNumber",
                table: "FinishedBoards",
                columns: new[] { "RunId", "BoardNumber" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FinishedBoardCosts");

            migrationBuilder.DropTable(name: "FinishedBoards");
        }
    }
}
