using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auth03LocalInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequireEmailInvitationApproval",
                table: "poker_groups",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "invitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProtectedEmail = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitations", x => x.Id);
                    table.UniqueConstraint("AK_invitations_Id_GroupId", x => new { x.Id, x.GroupId });
                    table.CheckConstraint("CK_invitations_expiry", "\"ExpiresAt\" > \"CreatedAt\"");
                    table.ForeignKey(
                        name: "FK_invitations_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitations_profiles_ProfileId_GroupId",
                        columns: x => new { x.ProfileId, x.GroupId },
                        principalTable: "profiles",
                        principalColumns: new[] { "Id", "GroupId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitation_emails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProtectedMessage = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CapturedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitation_emails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_invitation_emails_invitations_InvitationId",
                        column: x => x.InvitationId,
                        principalTable: "invitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitation_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimProfile = table.Column<bool>(type: "boolean", nullable: false),
                    State = table.Column<short>(type: "smallint", nullable: false),
                    ProofHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ProofExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_invitation_requests", x => x.Id);
                    table.CheckConstraint("CK_invitation_requests_state", "\"State\" BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_invitation_requests_invitations_InvitationId_GroupId",
                        columns: x => new { x.InvitationId, x.GroupId },
                        principalTable: "invitations",
                        principalColumns: new[] { "Id", "GroupId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_invitation_requests_user_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_invitation_emails_CapturedAt_NextAttemptAt",
                table: "invitation_emails",
                columns: new[] { "CapturedAt", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_invitation_emails_InvitationId",
                table: "invitation_emails",
                column: "InvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_invitation_requests_AccountId",
                table: "invitation_requests",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_invitation_requests_InvitationId_AccountId",
                table: "invitation_requests",
                columns: new[] { "InvitationId", "AccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_invitation_requests_InvitationId_GroupId",
                table: "invitation_requests",
                columns: new[] { "InvitationId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_invitations_GroupId_CreatedAt",
                table: "invitations",
                columns: new[] { "GroupId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_invitations_ProfileId_GroupId",
                table: "invitations",
                columns: new[] { "ProfileId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_invitations_TokenHash",
                table: "invitations",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM invitations) THEN
                        RAISE EXCEPTION 'Cannot remove invitation history; restore or archive it under an approved retention procedure';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "invitation_emails");

            migrationBuilder.DropTable(
                name: "invitation_requests");

            migrationBuilder.DropTable(
                name: "invitations");

            migrationBuilder.DropColumn(
                name: "RequireEmailInvitationApproval",
                table: "poker_groups");
        }
    }
}
