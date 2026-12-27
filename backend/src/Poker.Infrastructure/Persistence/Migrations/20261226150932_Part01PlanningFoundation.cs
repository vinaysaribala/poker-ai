using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Part01PlanningFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LifecycleState",
                table: "game_participants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ReturnPurpose",
                table: "financial_entries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_financial_entries_Id_GameId_EntryType",
                table: "financial_entries",
                columns: new[] { "Id", "GameId", "EntryType" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_financial_entries_Id_GameId_ParticipantId_EntryType",
                table: "financial_entries",
                columns: new[] { "Id", "GameId", "ParticipantId", "EntryType" });

            migrationBuilder.CreateTable(
                name: "financial_reversals",
                columns: table => new
                {
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalEntryType = table.Column<int>(type: "integer", nullable: false),
                    ReversalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReversalEntryType = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_reversals", x => new { x.GameId, x.OriginalEntryId });
                    table.CheckConstraint("CK_financial_reversals_reason", "length(trim(\"Reason\")) BETWEEN 1 AND 500");
                    table.CheckConstraint("CK_financial_reversals_types", "\"OriginalEntryType\" IN (0, 1, 2, 3) AND \"ReversalEntryType\" = 4");
                    table.ForeignKey(
                        name: "FK_financial_reversals_financial_entries_OriginalEntryId_GameI~",
                        columns: x => new { x.OriginalEntryId, x.GameId, x.ParticipantId, x.OriginalEntryType },
                        principalTable: "financial_entries",
                        principalColumns: new[] { "Id", "GameId", "ParticipantId", "EntryType" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_reversals_financial_entries_ReversalEntryId_GameI~",
                        columns: x => new { x.ReversalEntryId, x.GameId, x.ParticipantId, x.ReversalEntryType },
                        principalTable: "financial_entries",
                        principalColumns: new[] { "Id", "GameId", "ParticipantId", "EntryType" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "return_adjustment_links",
                columns: table => new
                {
                    ReturnEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdjustmentEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReturnEntryType = table.Column<int>(type: "integer", nullable: false),
                    AdjustmentEntryType = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_return_adjustment_links", x => new { x.ReturnEntryId, x.AdjustmentEntryId });
                    table.CheckConstraint("CK_return_adjustment_link_types", "\"ReturnEntryType\" = 1 AND \"AdjustmentEntryType\" = 3");
                    table.ForeignKey(
                        name: "FK_return_adjustment_links_financial_entries_AdjustmentEntryId~",
                        columns: x => new { x.AdjustmentEntryId, x.GameId, x.AdjustmentEntryType },
                        principalTable: "financial_entries",
                        principalColumns: new[] { "Id", "GameId", "EntryType" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_return_adjustment_links_financial_entries_ReturnEntryId_Gam~",
                        columns: x => new { x.ReturnEntryId, x.GameId, x.ReturnEntryType },
                        principalTable: "financial_entries",
                        principalColumns: new[] { "Id", "GameId", "EntryType" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settlement_proposals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceGameVersion = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settlement_proposals", x => x.Id);
                    table.UniqueConstraint("AK_settlement_proposals_Id_GameId", x => new { x.Id, x.GameId });
                    table.CheckConstraint("CK_settlement_proposals_status", "\"Status\" IN (0, 1, 2)");
                    table.CheckConstraint("CK_settlement_proposals_version", "\"SourceGameVersion\" > 0");
                    table.ForeignKey(
                        name: "FK_settlement_proposals_games_GameId",
                        column: x => x.GameId,
                        principalTable: "games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settlement_instructions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    PayerParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientParticipantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settlement_instructions", x => x.Id);
                    table.UniqueConstraint("AK_settlement_instructions_Id_GameId", x => new { x.Id, x.GameId });
                    table.CheckConstraint("CK_settlement_instructions_distinct_participants", "\"PayerParticipantId\" <> \"RecipientParticipantId\"");
                    table.ForeignKey(
                        name: "FK_settlement_instructions_game_participants_PayerParticipantI~",
                        columns: x => new { x.PayerParticipantId, x.GameId },
                        principalTable: "game_participants",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_settlement_instructions_game_participants_RecipientParticip~",
                        columns: x => new { x.RecipientParticipantId, x.GameId },
                        principalTable: "game_participants",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_settlement_instructions_settlement_proposals_ProposalId_Gam~",
                        columns: x => new { x.ProposalId, x.GameId },
                        principalTable: "settlement_proposals",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "settlement_allocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InstructionId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinorUnitAmount = table.Column<decimal>(type: "numeric", nullable: false),
                    Origin = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settlement_allocations", x => x.Id);
                    table.CheckConstraint("CK_settlement_allocations_amount", "\"MinorUnitAmount\" BETWEEN 1 AND 9999999999999999 AND scale(\"MinorUnitAmount\") = 0");
                    table.CheckConstraint("CK_settlement_allocations_origin", "\"Origin\" IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_settlement_allocations_settlement_instructions_InstructionI~",
                        columns: x => new { x.InstructionId, x.GameId },
                        principalTable: "settlement_instructions",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_game_participants_lifecycle_state",
                table: "game_participants",
                sql: "\"LifecycleState\" IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_return_purpose",
                table: "financial_entries",
                sql: "\"ReturnPurpose\" IS NULL OR (\"EntryType\" = 1 AND \"ReturnPurpose\" IN (1, 2))");

            migrationBuilder.CreateIndex(
                name: "IX_financial_reversals_OriginalEntryId_GameId_ParticipantId_Or~",
                table: "financial_reversals",
                columns: new[] { "OriginalEntryId", "GameId", "ParticipantId", "OriginalEntryType" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_reversals_ReversalEntryId",
                table: "financial_reversals",
                column: "ReversalEntryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_reversals_ReversalEntryId_GameId_ParticipantId_Re~",
                table: "financial_reversals",
                columns: new[] { "ReversalEntryId", "GameId", "ParticipantId", "ReversalEntryType" });

            migrationBuilder.CreateIndex(
                name: "IX_return_adjustment_links_AdjustmentEntryId_GameId_Adjustment~",
                table: "return_adjustment_links",
                columns: new[] { "AdjustmentEntryId", "GameId", "AdjustmentEntryType" });

            migrationBuilder.CreateIndex(
                name: "IX_return_adjustment_links_ReturnEntryId_GameId_ReturnEntryType",
                table: "return_adjustment_links",
                columns: new[] { "ReturnEntryId", "GameId", "ReturnEntryType" });

            migrationBuilder.CreateIndex(
                name: "IX_settlement_allocations_InstructionId_GameId",
                table: "settlement_allocations",
                columns: new[] { "InstructionId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_settlement_instructions_PayerParticipantId_GameId",
                table: "settlement_instructions",
                columns: new[] { "PayerParticipantId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_settlement_instructions_ProposalId_GameId",
                table: "settlement_instructions",
                columns: new[] { "ProposalId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_settlement_instructions_ProposalId_PayerParticipantId_Recip~",
                table: "settlement_instructions",
                columns: new[] { "ProposalId", "PayerParticipantId", "RecipientParticipantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_settlement_instructions_RecipientParticipantId_GameId",
                table: "settlement_instructions",
                columns: new[] { "RecipientParticipantId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_settlement_proposals_GameId_SourceGameVersion",
                table: "settlement_proposals",
                columns: new[] { "GameId", "SourceGameVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM game_participants WHERE "LifecycleState" <> 0)
                        OR EXISTS (SELECT 1 FROM financial_entries WHERE "ReturnPurpose" IS NOT NULL OR "EntryType" = 4)
                        OR EXISTS (SELECT 1 FROM financial_reversals)
                        OR EXISTS (SELECT 1 FROM return_adjustment_links)
                        OR EXISTS (SELECT 1 FROM settlement_proposals) THEN
                        RAISE EXCEPTION 'Downgrade would discard participation, reversal or settlement history';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "financial_reversals");

            migrationBuilder.DropTable(
                name: "return_adjustment_links");

            migrationBuilder.DropTable(
                name: "settlement_allocations");

            migrationBuilder.DropTable(
                name: "settlement_instructions");

            migrationBuilder.DropTable(
                name: "settlement_proposals");

            migrationBuilder.DropCheckConstraint(
                name: "CK_game_participants_lifecycle_state",
                table: "game_participants");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_financial_entries_Id_GameId_EntryType",
                table: "financial_entries");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_financial_entries_Id_GameId_ParticipantId_EntryType",
                table: "financial_entries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_return_purpose",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "LifecycleState",
                table: "game_participants");

            migrationBuilder.DropColumn(
                name: "ReturnPurpose",
                table: "financial_entries");
        }
    }
}
