using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auth02GroupAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "PlayerEntryMode",
                table: "poker_groups",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<long>(
                name: "OrganizerPermissions",
                table: "memberships",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RevokedAt",
                table: "memberships",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_poker_groups_player_entry_mode",
                table: "poker_groups",
                sql: "\"PlayerEntryMode\" IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_memberships_organizer_permissions",
                table: "memberships",
                sql: "\"OrganizerPermissions\" IS NULL OR (\"Role\" = 1 AND \"OrganizerPermissions\" >= 0 AND (\"OrganizerPermissions\" & ~32767) = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_memberships_role",
                table: "memberships",
                sql: "\"Role\" IN (0, 1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_poker_groups_player_entry_mode",
                table: "poker_groups");

            migrationBuilder.DropCheckConstraint(
                name: "CK_memberships_organizer_permissions",
                table: "memberships");

            migrationBuilder.DropCheckConstraint(
                name: "CK_memberships_role",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "PlayerEntryMode",
                table: "poker_groups");

            migrationBuilder.DropColumn(
                name: "OrganizerPermissions",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "RevokedAt",
                table: "memberships");
        }
    }
}
