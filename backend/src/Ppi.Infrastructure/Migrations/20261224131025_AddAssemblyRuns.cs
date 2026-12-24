using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAssemblyRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NeedsCount",
                table: "Parts",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "AssemblyRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyRuns_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AssemblyBoards",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyBoards", x => new { x.RunId, x.Number });
                    table.ForeignKey(
                        name: "FK_AssemblyBoards_AssemblyRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "AssemblyRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AssemblySteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Session = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    PartId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    References = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    Value = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblySteps", x => x.Id);
                    table.CheckConstraint("CK_AssemblySteps_Quantity", "\"Quantity\" >= 1");
                    table.ForeignKey(
                        name: "FK_AssemblySteps_AssemblyRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "AssemblyRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AssemblySteps_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AssemblyPlacements",
                columns: table => new
                {
                    StepId = table.Column<Guid>(type: "uuid", nullable: false),
                    Board = table.Column<int>(type: "integer", nullable: false),
                    Taken = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyPlacements", x => new { x.StepId, x.Board });
                    table.ForeignKey(
                        name: "FK_AssemblyPlacements_AssemblySteps_StepId",
                        column: x => x.StepId,
                        principalTable: "AssemblySteps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyRuns_ProjectId",
                table: "AssemblyRuns",
                column: "ProjectId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AssemblySteps_PartId",
                table: "AssemblySteps",
                column: "PartId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AssemblySteps_RunId",
                table: "AssemblySteps",
                column: "RunId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AssemblyBoards");

            migrationBuilder.DropTable(name: "AssemblyPlacements");

            migrationBuilder.DropTable(name: "AssemblySteps");

            migrationBuilder.DropTable(name: "AssemblyRuns");

            migrationBuilder.DropColumn(name: "NeedsCount", table: "Parts");
        }
    }
}
