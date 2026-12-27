using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Exp02ExpenseAllocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "UsesGameDefaultContributors",
                table: "financial_entries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "ShareMinorUnits",
                table: "expense_contributors",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM financial_entries AS entry
                        WHERE entry."EntryType" = 2
                          AND (
                            NOT EXISTS (
                                SELECT 1
                                FROM expense_contributors AS contributor
                                WHERE contributor."FinancialEntryId" = entry."Id"
                                  AND contributor."GameId" = entry."GameId"
                            )
                            OR NOT EXISTS (
                                SELECT 1
                                FROM expense_contributors AS contributor
                                WHERE contributor."FinancialEntryId" = entry."Id"
                                  AND contributor."GameId" = entry."GameId"
                                  AND contributor."ParticipantId" = entry."ParticipantId"
                            )
                          )
                    ) THEN
                        RAISE EXCEPTION 'Cannot backfill an expense without its payer in the contributor split';
                    END IF;
                END $$;

                WITH ranked_contributors AS (
                    SELECT
                        contributor."FinancialEntryId",
                        contributor."ParticipantId",
                        entry."MinorUnitAmount"::bigint AS total_minor_units,
                        count(*) OVER (
                            PARTITION BY contributor."FinancialEntryId"
                        ) AS contributor_count,
                        row_number() OVER (
                            PARTITION BY contributor."FinancialEntryId"
                            ORDER BY participant."JoinOrder", participant."Id"
                        ) AS contributor_order
                    FROM expense_contributors AS contributor
                    JOIN financial_entries AS entry
                      ON entry."Id" = contributor."FinancialEntryId"
                     AND entry."GameId" = contributor."GameId"
                    JOIN game_participants AS participant
                      ON participant."Id" = contributor."ParticipantId"
                     AND participant."GameId" = contributor."GameId"
                    WHERE entry."EntryType" = 2
                )
                UPDATE expense_contributors AS contributor
                SET "ShareMinorUnits" =
                    ranked.total_minor_units / ranked.contributor_count
                    + CASE
                        WHEN ranked.contributor_order
                            <= ranked.total_minor_units % ranked.contributor_count
                        THEN 1 ELSE 0
                      END
                FROM ranked_contributors AS ranked
                WHERE contributor."FinancialEntryId" = ranked."FinancialEntryId"
                  AND contributor."ParticipantId" = ranked."ParticipantId";
                """);

            migrationBuilder.CreateTable(
                name: "game_expense_default_contributors",
                columns: table => new
                {
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_game_expense_default_contributors", x => new { x.GameId, x.ParticipantId });
                    table.ForeignKey(
                        name: "FK_game_expense_default_contributors_game_participants_Partici~",
                        columns: x => new { x.ParticipantId, x.GameId },
                        principalTable: "game_participants",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_expense_default_contributors",
                table: "financial_entries",
                sql: "\"EntryType\" = 2 OR NOT \"UsesGameDefaultContributors\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_expense_contributors_share_minor_units",
                table: "expense_contributors",
                sql: "\"ShareMinorUnits\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_game_expense_default_contributors_ParticipantId_GameId",
                table: "game_expense_default_contributors",
                columns: new[] { "ParticipantId", "GameId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_entries WHERE "EntryType" = 2)
                        OR EXISTS (SELECT 1 FROM game_expense_default_contributors) THEN
                        RAISE EXCEPTION 'Downgrade would discard expense allocation snapshots or game defaults';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "game_expense_default_contributors");

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_expense_default_contributors",
                table: "financial_entries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_expense_contributors_share_minor_units",
                table: "expense_contributors");

            migrationBuilder.DropColumn(
                name: "UsesGameDefaultContributors",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "ShareMinorUnits",
                table: "expense_contributors");
        }
    }
}
