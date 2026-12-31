using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Adj01ManualAdjustmentReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdjustmentReason",
                table: "financial_entries",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_adjustment_reason",
                table: "financial_entries",
                sql: "\"AdjustmentReason\" IS NULL OR (\"EntryType\" = 3 AND length(trim(\"AdjustmentReason\")) BETWEEN 1 AND 500)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_entries WHERE "AdjustmentReason" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Downgrade would discard adjustment reasons';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_adjustment_reason",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "AdjustmentReason",
                table: "financial_entries");
        }
    }
}
