using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Led01BuyIns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BuyInCapHalves",
                table: "games",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasHalfMinorUnit",
                table: "financial_entries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_games_buy_in_cap",
                table: "games",
                sql: "\"BuyInCapHalves\" BETWEEN 1 AND 200000");

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_half_minor",
                table: "financial_entries",
                sql: "NOT \"HasHalfMinorUnit\" OR (\"EntryType\" = 0 AND \"MinorUnitAmount\" >= 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_entries WHERE "HasHalfMinorUnit")
                        OR EXISTS (SELECT 1 FROM games WHERE "BuyInCapHalves" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Downgrade would discard exact buy-in amounts or caps';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_games_buy_in_cap",
                table: "games");

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_half_minor",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "BuyInCapHalves",
                table: "games");

            migrationBuilder.DropColumn(
                name: "HasHalfMinorUnit",
                table: "financial_entries");
        }
    }
}
