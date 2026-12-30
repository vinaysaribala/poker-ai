using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auth04OwnershipTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ownership_transfers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    InitiatorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousOwnerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerVersion = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ownership_transfers", x => x.Id);
                    table.CheckConstraint("CK_ownership_transfers_different_accounts", "\"PreviousOwnerAccountId\" <> \"RecipientAccountId\"");
                    table.CheckConstraint("CK_ownership_transfers_expiry", "\"ExpiresAt\" > \"CreatedAt\"");
                    table.CheckConstraint("CK_ownership_transfers_state", "\"State\" IN ('Pending', 'Accepted', 'Declined', 'Cancelled', 'Superseded')");
                    table.ForeignKey(
                        name: "FK_ownership_transfers_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ownership_transfers_user_accounts_InitiatorAccountId",
                        column: x => x.InitiatorAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ownership_transfers_user_accounts_PreviousOwnerAccountId",
                        column: x => x.PreviousOwnerAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ownership_transfers_user_accounts_RecipientAccountId",
                        column: x => x.RecipientAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ownership_transfers_GroupId_RecipientAccountId_State",
                table: "ownership_transfers",
                columns: new[] { "GroupId", "RecipientAccountId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_ownership_transfers_InitiatorAccountId",
                table: "ownership_transfers",
                column: "InitiatorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ownership_transfers_PreviousOwnerAccountId",
                table: "ownership_transfers",
                column: "PreviousOwnerAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ownership_transfers_RecipientAccountId",
                table: "ownership_transfers",
                column: "RecipientAccountId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    RAISE EXCEPTION 'AUTH-04 downgrade is disabled; ownership history requires forward recovery'
                        USING ERRCODE = '0A000';
                END $$;
                """);
        }
    }
}
