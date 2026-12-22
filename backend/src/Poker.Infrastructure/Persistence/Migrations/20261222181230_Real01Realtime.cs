using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Real01Realtime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "RealtimeVersion",
                table: "poker_groups",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "realtime_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ResourceId = table.Column<Guid>(type: "uuid", nullable: true),
                    GroupVersion = table.Column<long>(type: "bigint", nullable: false),
                    ResourceVersion = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_realtime_outbox", x => x.Id);
                    table.CheckConstraint("CK_realtime_outbox_resource_type", "\"ResourceType\" IN ('group', 'game', 'membership')");
                    table.CheckConstraint("CK_realtime_outbox_versions", "\"GroupVersion\" > 0 AND \"ResourceVersion\" >= 0");
                    table.ForeignKey(
                        name: "FK_realtime_outbox_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_poker_groups_realtime_version",
                table: "poker_groups",
                sql: "\"RealtimeVersion\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_realtime_outbox_CreatedAt_Id",
                table: "realtime_outbox",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_realtime_outbox_GroupId",
                table: "realtime_outbox",
                column: "GroupId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "realtime_outbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_poker_groups_realtime_version",
                table: "poker_groups");

            migrationBuilder.DropColumn(
                name: "RealtimeVersion",
                table: "poker_groups");
        }
    }
}
