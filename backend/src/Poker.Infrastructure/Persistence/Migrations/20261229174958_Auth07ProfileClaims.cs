using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auth07ProfileClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProtectedClaimContact",
                table: "profiles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimCodeHash",
                table: "poker_groups",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedClaimCode",
                table: "poker_groups",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "profile_claims",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProtectedPayload = table.Column<string>(type: "text", nullable: false),
                    ProtectedMessage = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_claims", x => x.Id);
                    table.CheckConstraint("CK_profile_claims_attempts", "\"Attempts\" >= 0");
                    table.CheckConstraint("CK_profile_claims_pending_group", "\"State\" <> 'Pending' OR \"GroupId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_profile_claims_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_profile_claims_user_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_poker_groups_ClaimCodeHash",
                table: "poker_groups",
                column: "ClaimCodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_profile_claims_AccountId_CreatedAt",
                table: "profile_claims",
                columns: new[] { "AccountId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_profile_claims_CreatedAt",
                table: "profile_claims",
                column: "CreatedAt",
                filter: "\"ProtectedMessage\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_profile_claims_GroupId_AccountId",
                table: "profile_claims",
                columns: new[] { "GroupId", "AccountId" },
                unique: true,
                filter: "\"State\" = 'Pending'");

            migrationBuilder.Sql("""
                -- Invalidate pre-upgrade settings forms and retire self-entry without touching the ledger.
                UPDATE poker_groups
                SET "PlayerEntryMode" = 0, "SettingsVersion" = "SettingsVersion" + 1
                WHERE "PlayerEntryMode" <> 0;

                -- Mixed-version writers must not silently restore Direct or ApprovalRequired.
                CREATE FUNCTION auth07_read_only_player() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    NEW."PlayerEntryMode" := 0;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER auth07_read_only_player
                BEFORE INSERT OR UPDATE OF "PlayerEntryMode" ON poker_groups
                FOR EACH ROW WHEN (NEW."PlayerEntryMode" IN (1, 2))
                EXECUTE FUNCTION auth07_read_only_player();

                -- Retain prior decisions and pending rows, never treat an invitation as contact proof.
                UPDATE invitation_requests
                SET "ProofHash" = NULL, "ProofExpiresAt" = NULL
                WHERE "ClaimProfile" AND "State" IN (0, 1);

                CREATE FUNCTION auth07_block_legacy_approval() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW."State" = 2 AND (NEW."ClaimProfile"
                        OR (TG_OP = 'UPDATE' AND OLD."ClaimProfile")) THEN
                        RAISE EXCEPTION 'A legacy profile claim cannot grant access'
                            USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER auth07_block_legacy_approval
                BEFORE INSERT OR UPDATE OF "State", "ClaimProfile" ON invitation_requests
                FOR EACH ROW EXECUTE FUNCTION auth07_block_legacy_approval();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    RAISE EXCEPTION 'AUTH-07 downgrade is disabled; use a reviewed forward recovery'
                        USING ERRCODE = '0A000';
                END $$;
                """);
        }
    }
}
