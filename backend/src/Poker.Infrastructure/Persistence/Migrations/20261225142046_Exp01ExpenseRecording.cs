using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Exp01ExpenseRecording : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExpenseCategory",
                table: "financial_entries",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExpenseDescription",
                table: "financial_entries",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExpenseNote",
                table: "financial_entries",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_financial_entries_Id_GameId",
                table: "financial_entries",
                columns: new[] { "Id", "GameId" });

            migrationBuilder.CreateTable(
                name: "expense_contributors",
                columns: table => new
                {
                    FinancialEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expense_contributors", x => new { x.FinancialEntryId, x.ParticipantId });
                    table.ForeignKey(
                        name: "FK_expense_contributors_financial_entries_FinancialEntryId_Gam~",
                        columns: x => new { x.FinancialEntryId, x.GameId },
                        principalTable: "financial_entries",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_expense_contributors_game_participants_ParticipantId_GameId",
                        columns: x => new { x.ParticipantId, x.GameId },
                        principalTable: "game_participants",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_expense_fields",
                table: "financial_entries",
                sql: "(\"EntryType\" = 2 AND \"MinorUnitAmount\" BETWEEN 1 AND 100000000 AND \"PointQuantity\" = 0 AND \"ExpenseDescription\" IS NOT NULL AND length(trim(\"ExpenseDescription\")) BETWEEN 1 AND 200) OR (\"EntryType\" <> 2 AND \"ExpenseDescription\" IS NULL AND \"ExpenseCategory\" IS NULL AND \"ExpenseNote\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_expense_contributors_FinancialEntryId_GameId",
                table: "expense_contributors",
                columns: new[] { "FinancialEntryId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_expense_contributors_GameId_ParticipantId",
                table: "expense_contributors",
                columns: new[] { "GameId", "ParticipantId" });

            migrationBuilder.CreateIndex(
                name: "IX_expense_contributors_ParticipantId_GameId",
                table: "expense_contributors",
                columns: new[] { "ParticipantId", "GameId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_entries WHERE "EntryType" = 2)
                        OR EXISTS (SELECT 1 FROM expense_contributors) THEN
                        RAISE EXCEPTION 'Downgrade would discard expense details or contributors';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "expense_contributors");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_financial_entries_Id_GameId",
                table: "financial_entries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_expense_fields",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "ExpenseCategory",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "ExpenseDescription",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "ExpenseNote",
                table: "financial_entries");
        }
    }
}
