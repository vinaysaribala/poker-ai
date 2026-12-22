using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Grp01GroupSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DefaultBuyInAmount",
                table: "poker_groups",
                type: "numeric",
                nullable: false,
                defaultValue: 10m);

            migrationBuilder.AddColumn<long>(
                name: "DefaultPointsPerBuyIn",
                table: "poker_groups",
                type: "bigint",
                nullable: false,
                defaultValue: 200L);

            migrationBuilder.AddColumn<long>(
                name: "SettingsVersion",
                table: "poker_groups",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddCheckConstraint(
                name: "CK_poker_groups_default_buy_in",
                table: "poker_groups",
                sql: "\"DefaultBuyInAmount\" >= 0.01 AND \"DefaultBuyInAmount\" <= 100000 AND scale(\"DefaultBuyInAmount\") <= 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_poker_groups_default_points",
                table: "poker_groups",
                sql: "\"DefaultPointsPerBuyIn\" > 0 AND \"DefaultPointsPerBuyIn\" <= 1000000 AND \"DefaultPointsPerBuyIn\" % 2 = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_poker_groups_settings_version",
                table: "poker_groups",
                sql: "\"SettingsVersion\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_poker_groups_default_buy_in",
                table: "poker_groups");

            migrationBuilder.DropCheckConstraint(
                name: "CK_poker_groups_default_points",
                table: "poker_groups");

            migrationBuilder.DropCheckConstraint(
                name: "CK_poker_groups_settings_version",
                table: "poker_groups");

            migrationBuilder.DropColumn(
                name: "DefaultBuyInAmount",
                table: "poker_groups");

            migrationBuilder.DropColumn(
                name: "DefaultPointsPerBuyIn",
                table: "poker_groups");

            migrationBuilder.DropColumn(
                name: "SettingsVersion",
                table: "poker_groups");
        }
    }
}
