using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ppi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAssemblyPhases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PhaseId",
                table: "AssemblySteps",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "AssemblyPhases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(
                        type: "character varying(60)",
                        maxLength: 60,
                        nullable: false
                    ),
                    Kind = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    Position = table.Column<int>(type: "integer", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyPhases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssemblyPhases_AssemblyRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "AssemblyRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AssemblyChecks",
                columns: table => new
                {
                    PhaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Board = table.Column<int>(type: "integer", nullable: false),
                    Passed = table.Column<bool>(type: "boolean", nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssemblyChecks", x => new { x.PhaseId, x.Board });
                    table.ForeignKey(
                        name: "FK_AssemblyChecks_AssemblyPhases_PhaseId",
                        column: x => x.PhaseId,
                        principalTable: "AssemblyPhases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            // Every run had the same three phases until now.
            migrationBuilder.Sql(
                """
                INSERT INTO "AssemblyPhases" ("Id", "RunId", "Name", "Kind", "Position")
                SELECT gen_random_uuid(), r."Id", p."Name", p."Kind", p."Position"
                FROM "AssemblyRuns" r
                CROSS JOIN (VALUES
                    ('Top side', 'Top', 0),
                    ('Test', 'Test', 1),
                    ('Bottom side', 'Bottom', 2)
                ) AS p ("Name", "Kind", "Position");

                UPDATE "AssemblySteps" s
                SET "PhaseId" = p."Id"
                FROM "AssemblyPhases" p
                WHERE p."RunId" = s."RunId" AND p."Kind" = s."Session";
                """
            );

            // A board with every step placed was finished, even if the user never marked its test.
            migrationBuilder.Sql(
                """
                INSERT INTO "AssemblyChecks" ("PhaseId", "Board", "Passed")
                SELECT p."Id", b."Number", b."Status" <> 'SetAside'
                FROM "AssemblyBoards" b
                JOIN "AssemblyPhases" p ON p."RunId" = b."RunId" AND p."Kind" = 'Test'
                WHERE b."Status" <> 'Untested'
                    OR NOT EXISTS (
                        SELECT 1
                        FROM "AssemblySteps" s
                        WHERE s."RunId" = b."RunId"
                            AND NOT EXISTS (
                                SELECT 1
                                FROM "AssemblyPlacements" a
                                WHERE a."StepId" = s."Id" AND a."Board" = b."Number"
                            )
                    );
                """
            );

            migrationBuilder.AlterColumn<Guid>(
                name: "PhaseId",
                table: "AssemblySteps",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true
            );

            migrationBuilder.DropColumn(name: "Session", table: "AssemblySteps");

            migrationBuilder.DropColumn(name: "Status", table: "AssemblyBoards");

            migrationBuilder.CreateIndex(
                name: "IX_AssemblySteps_PhaseId",
                table: "AssemblySteps",
                column: "PhaseId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AssemblyPhases_RunId",
                table: "AssemblyPhases",
                column: "RunId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_AssemblySteps_AssemblyPhases_PhaseId",
                table: "AssemblySteps",
                column: "PhaseId",
                principalTable: "AssemblyPhases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Session",
                table: "AssemblySteps",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Bottom"
            );

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "AssemblyBoards",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Untested"
            );

            // Only the top phases are the top session, and only failed tests are kept apart.
            migrationBuilder.Sql(
                """
                UPDATE "AssemblySteps" s
                SET "Session" = 'Top'
                FROM "AssemblyPhases" p
                WHERE p."Id" = s."PhaseId" AND p."Kind" = 'Top';

                UPDATE "AssemblyBoards" b
                SET "Status" = c."Status"
                FROM (
                    SELECT p."RunId", c."Board",
                        CASE WHEN bool_and(c."Passed") THEN 'Works' ELSE 'SetAside' END AS "Status"
                    FROM "AssemblyChecks" c
                    JOIN "AssemblyPhases" p ON p."Id" = c."PhaseId"
                    WHERE p."Kind" = 'Test'
                    GROUP BY p."RunId", c."Board"
                ) c
                WHERE c."RunId" = b."RunId" AND c."Board" = b."Number";
                """
            );

            migrationBuilder.DropForeignKey(
                name: "FK_AssemblySteps_AssemblyPhases_PhaseId",
                table: "AssemblySteps"
            );

            migrationBuilder.DropTable(name: "AssemblyChecks");

            migrationBuilder.DropTable(name: "AssemblyPhases");

            migrationBuilder.DropIndex(name: "IX_AssemblySteps_PhaseId", table: "AssemblySteps");

            migrationBuilder.DropColumn(name: "PhaseId", table: "AssemblySteps");
        }
    }
}
