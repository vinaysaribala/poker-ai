using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Part01AdjustmentProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AdjustmentLinkage",
                table: "financial_entries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_financial_adjustment_linkage",
                table: "financial_entries",
                sql: "\"AdjustmentLinkage\" IS NULL OR (\"EntryType\" = 3 AND \"AdjustmentLinkage\" IN (1, 2))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM financial_entries WHERE "AdjustmentLinkage" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Downgrade would discard adjustment provenance';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_financial_adjustment_linkage",
                table: "financial_entries");

            migrationBuilder.DropColumn(
                name: "AdjustmentLinkage",
                table: "financial_entries");
        }
    }
}
