using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Txn01FinancialCommands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_financial_entries_ActorAccountId_IdempotencyKey",
                table: "financial_entries");

            migrationBuilder.AddColumn<Guid>(
                name: "FinancialCommandId",
                table: "financial_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "financial_commands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ResultJson = table.Column<string>(type: "text", nullable: false),
                    ResultVersion = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_commands", x => x.Id);
                    table.UniqueConstraint("AK_financial_commands_Id_GameId_ActorAccountId", x => new { x.Id, x.GameId, x.ActorAccountId });
                    table.CheckConstraint("CK_financial_commands_result_size", "length(\"ResultJson\") <= 32768");
                    table.CheckConstraint("CK_financial_commands_version", "\"ResultVersion\" > 0");
                    table.ForeignKey(
                        name: "FK_financial_commands_games_GameId_GroupId",
                        columns: x => new { x.GameId, x.GroupId },
                        principalTable: "games",
                        principalColumns: new[] { "Id", "GroupId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_commands_user_accounts_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_ActorAccountId_IdempotencyKey",
                table: "financial_entries",
                columns: new[] { "ActorAccountId", "IdempotencyKey" },
                unique: true,
                filter: "\"FinancialCommandId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_FinancialCommandId_GameId_ActorAccountId",
                table: "financial_entries",
                columns: new[] { "FinancialCommandId", "GameId", "ActorAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_commands_ActorAccountId",
                table: "financial_commands",
                column: "ActorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_financial_commands_GameId_GroupId",
                table: "financial_commands",
                columns: new[] { "GameId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_commands_GroupId_GameId_ActorAccountId_Idempotenc~",
                table: "financial_commands",
                columns: new[] { "GroupId", "GameId", "ActorAccountId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_financial_entries_financial_commands_FinancialCommandId_Gam~",
                table: "financial_entries",
                columns: new[] { "FinancialCommandId", "GameId", "ActorAccountId" },
                principalTable: "financial_commands",
                principalColumns: new[] { "Id", "GameId", "ActorAccountId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_financial_entries_financial_commands_FinancialCommandId_Gam~",
                table: "financial_entries");

            migrationBuilder.DropTable(
                name: "financial_commands");

            migrationBuilder.DropIndex(
                name: "IX_financial_entries_ActorAccountId_IdempotencyKey",
                table: "financial_entries");

            migrationBuilder.DropIndex(
                name: "IX_financial_entries_FinancialCommandId_GameId_ActorAccountId",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "FinancialCommandId",
                table: "financial_entries");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_ActorAccountId_IdempotencyKey",
                table: "financial_entries",
                columns: new[] { "ActorAccountId", "IdempotencyKey" },
                unique: true);
        }
    }
}
