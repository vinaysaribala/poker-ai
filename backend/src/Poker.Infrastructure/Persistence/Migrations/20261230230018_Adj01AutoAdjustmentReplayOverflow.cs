using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Adj01AutoAdjustmentReplayOverflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AutoAdjustmentResultJson",
                table: "financial_commands",
                type: "text",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_commands_auto_adjustment_overflow",
                table: "financial_commands",
                sql: "\"AutoAdjustmentResultJson\" IS NULL OR \"ResultJson\" = '{\"AutoAdjustmentOverflow\":true}'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_commands WHERE "AutoAdjustmentResultJson" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Downgrade would discard automatic adjustment replay data';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_commands_auto_adjustment_overflow",
                table: "financial_commands");

            migrationBuilder.DropColumn(
                name: "AutoAdjustmentResultJson",
                table: "financial_commands");
        }
    }
}
