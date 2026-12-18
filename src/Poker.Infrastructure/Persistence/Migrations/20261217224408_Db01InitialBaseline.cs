using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Db01InitialBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "poker_groups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsArchived = table.Column<bool>(type: "boolean", nullable: false),
                    OwnerVersion = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_poker_groups", x => x.Id);
                    table.CheckConstraint("CK_poker_groups_currency", "\"CurrencyCode\" IN ('USD', 'INR')");
                });

            migrationBuilder.CreateTable(
                name: "user_accounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Subject = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "games",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyCode = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    BuyInAmount = table.Column<decimal>(type: "numeric", nullable: false),
                    PointsPerBuyIn = table.Column<long>(type: "bigint", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RowVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_games", x => x.Id);
                    table.UniqueConstraint("AK_games_Id_GroupId", x => new { x.Id, x.GroupId });
                    table.CheckConstraint("CK_games_buy_in", "\"BuyInAmount\" >= 0.01 AND \"BuyInAmount\" <= 100000 AND scale(\"BuyInAmount\") <= 2");
                    table.CheckConstraint("CK_games_currency", "\"CurrencyCode\" IN ('USD', 'INR')");
                    table.CheckConstraint("CK_games_points", "\"PointsPerBuyIn\" > 0 AND \"PointsPerBuyIn\" <= 1000000 AND (\"PointsPerBuyIn\" % 2) = 0");
                    table.ForeignKey(
                        name: "FK_games_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    Operation = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Target = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ResourceVersion = table.Column<long>(type: "bigint", nullable: true),
                    PayloadFingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_audit_events_poker_groups_TargetGroupId",
                        column: x => x.TargetGroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_audit_events_user_accounts_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "memberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_memberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_memberships_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_memberships_user_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "profiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    DisplayName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profiles", x => x.Id);
                    table.UniqueConstraint("AK_profiles_Id_GroupId", x => new { x.Id, x.GroupId });
                    table.ForeignKey(
                        name: "FK_profiles_poker_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "poker_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_profiles_user_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "game_participants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinOrder = table.Column<int>(type: "integer", nullable: false),
                    IsHost = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_game_participants", x => x.Id);
                    table.UniqueConstraint("AK_game_participants_Id_GameId", x => new { x.Id, x.GameId });
                    table.ForeignKey(
                        name: "FK_game_participants_games_GameId_GroupId",
                        columns: x => new { x.GameId, x.GroupId },
                        principalTable: "games",
                        principalColumns: new[] { "Id", "GroupId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_game_participants_profiles_ProfileId_GroupId",
                        columns: x => new { x.ProfileId, x.GroupId },
                        principalTable: "profiles",
                        principalColumns: new[] { "Id", "GroupId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "financial_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryType = table.Column<int>(type: "integer", nullable: false),
                    MinorUnitAmount = table.Column<decimal>(type: "numeric", nullable: false),
                    PointQuantity = table.Column<long>(type: "bigint", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_entries", x => x.Id);
                    table.CheckConstraint("CK_financial_entries_minor_unit_amount", "\"MinorUnitAmount\" BETWEEN -9999999999999999 AND 9999999999999999 AND scale(\"MinorUnitAmount\") = 0");
                    table.ForeignKey(
                        name: "FK_financial_entries_game_participants_ParticipantId_GameId",
                        columns: x => new { x.ParticipantId, x.GameId },
                        principalTable: "game_participants",
                        principalColumns: new[] { "Id", "GameId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_games_GameId",
                        column: x => x.GameId,
                        principalTable: "games",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_user_accounts_ActorAccountId",
                        column: x => x.ActorAccountId,
                        principalTable: "user_accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_audit_events_ActorAccountId",
                table: "audit_events",
                column: "ActorAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_events_CorrelationId",
                table: "audit_events",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_events_TargetGroupId_OccurredAt",
                table: "audit_events",
                columns: new[] { "TargetGroupId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_ActorAccountId_IdempotencyKey",
                table: "financial_entries",
                columns: new[] { "ActorAccountId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_GameId_ParticipantId_RecordedAt",
                table: "financial_entries",
                columns: new[] { "GameId", "ParticipantId", "RecordedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_ParticipantId_GameId",
                table: "financial_entries",
                columns: new[] { "ParticipantId", "GameId" });

            migrationBuilder.CreateIndex(
                name: "IX_game_participants_GameId_GroupId",
                table: "game_participants",
                columns: new[] { "GameId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_game_participants_GameId_JoinOrder",
                table: "game_participants",
                columns: new[] { "GameId", "JoinOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_game_participants_GameId_ProfileId",
                table: "game_participants",
                columns: new[] { "GameId", "ProfileId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_game_participants_ProfileId_GroupId",
                table: "game_participants",
                columns: new[] { "ProfileId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_games_GroupId_StartedAt_Id",
                table: "games",
                columns: new[] { "GroupId", "StartedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_games_GroupId_State",
                table: "games",
                columns: new[] { "GroupId", "State" });

            migrationBuilder.CreateIndex(
                name: "IX_memberships_AccountId",
                table: "memberships",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_memberships_GroupId",
                table: "memberships",
                column: "GroupId",
                unique: true,
                filter: "\"Role\" = 2");

            migrationBuilder.CreateIndex(
                name: "IX_memberships_GroupId_AccountId",
                table: "memberships",
                columns: new[] { "GroupId", "AccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_poker_groups_IsArchived_CreatedAt",
                table: "poker_groups",
                columns: new[] { "IsArchived", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_profiles_AccountId",
                table: "profiles",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_profiles_GroupId",
                table: "profiles",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_profiles_GroupId_AccountId",
                table: "profiles",
                columns: new[] { "GroupId", "AccountId" },
                unique: true,
                filter: "\"AccountId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_user_accounts_Issuer_Subject",
                table: "user_accounts",
                columns: new[] { "Issuer", "Subject" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION touch_db01_owner_version(
                    target_group_id uuid
                )
                RETURNS void
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    UPDATE "poker_groups"
                    SET "OwnerVersion" = "OwnerVersion" + 1
                    WHERE "Id" = target_group_id;
                END;
                $function$;

                CREATE OR REPLACE FUNCTION validate_db01_owner_change()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                DECLARE
                    target_group_id uuid;
                    source_id uuid;
                    destination_id uuid;
                BEGIN
                    IF TG_TABLE_NAME = 'memberships' THEN
                        IF TG_OP = 'UPDATE'
                           AND OLD."GroupId" <> NEW."GroupId"
                           AND OLD."Role" = 2
                        THEN
                            source_id := OLD."GroupId";
                            destination_id := NEW."GroupId";

                            PERFORM "Id"
                            FROM "poker_groups"
                            WHERE "Id" IN (source_id, destination_id)
                            ORDER BY "Id"
                            FOR UPDATE;

                            UPDATE "poker_groups"
                            SET "OwnerVersion" = "OwnerVersion" + 1
                            WHERE "Id" IN (source_id, destination_id);

                            IF EXISTS (
                                SELECT 1
                                FROM "poker_groups"
                                WHERE "Id" = source_id
                                  AND "IsArchived" = FALSE
                                  AND (
                                    SELECT COUNT(*)
                                    FROM "memberships"
                                    WHERE "GroupId" = source_id
                                      AND "Role" = 2
                                  ) <> 1
                            ) THEN
                                RAISE EXCEPTION
                                    'source active poker group lost its owner';
                            END IF;

                            IF EXISTS (
                                SELECT 1
                                FROM "poker_groups"
                                WHERE "Id" = destination_id
                                  AND "IsArchived" = FALSE
                                  AND (
                                    SELECT COUNT(*)
                                    FROM "memberships"
                                    WHERE "GroupId" = destination_id
                                      AND "Role" = 2
                                  ) <> 1
                            ) THEN
                                RAISE EXCEPTION
                                    'destination active poker group must retain exactly one owner';
                            END IF;
                        ELSE
                            target_group_id := CASE
                                WHEN TG_OP = 'DELETE' THEN OLD."GroupId"
                                ELSE NEW."GroupId"
                            END;
                            PERFORM touch_db01_owner_version(target_group_id);

                            IF EXISTS (
                                SELECT 1
                                FROM "poker_groups"
                                WHERE "Id" = target_group_id
                                  AND "IsArchived" = FALSE
                                  AND (
                                    SELECT COUNT(*)
                                    FROM "memberships"
                                    WHERE "GroupId" = target_group_id
                                      AND "Role" = 2
                                  ) <> 1
                            ) THEN
                                RAISE EXCEPTION
                                    'active poker group requires exactly one owner membership';
                            END IF;
                        END IF;
                    ELSE
                        target_group_id := NEW."Id";
                        PERFORM "Id"
                        FROM "poker_groups"
                        WHERE "Id" = target_group_id
                        FOR UPDATE;
                        NEW."OwnerVersion" := OLD."OwnerVersion" + 1;

                        IF NEW."IsArchived" = FALSE
                           AND (
                                SELECT COUNT(*)
                                FROM "memberships"
                                WHERE "GroupId" = target_group_id
                                  AND "Role" = 2
                           ) <> 1
                        THEN
                            RAISE EXCEPTION
                                'active poker group requires exactly one owner membership';
                        END IF;
                    END IF;
                    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
                END;
                $function$;

                CREATE CONSTRAINT TRIGGER "TR_memberships_owner_version"
                AFTER INSERT OR UPDATE OR DELETE ON "memberships"
                DEFERRABLE INITIALLY DEFERRED
                FOR EACH ROW EXECUTE FUNCTION validate_db01_owner_change();

                CREATE TRIGGER "TR_poker_groups_owner_version"
                BEFORE UPDATE OF "IsArchived", "OwnerVersion" ON "poker_groups"
                FOR EACH ROW EXECUTE FUNCTION validate_db01_owner_change();

                CREATE CONSTRAINT TRIGGER "TR_poker_groups_owner_insert"
                AFTER INSERT OR UPDATE OF "IsArchived" ON "poker_groups"
                DEFERRABLE INITIALLY DEFERRED
                FOR EACH ROW EXECUTE FUNCTION validate_db01_owner_change();
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_poker_groups_owner_insert" ON "poker_groups";
                DROP TRIGGER IF EXISTS "TR_poker_groups_owner_version" ON "poker_groups";
                DROP TRIGGER IF EXISTS "TR_memberships_owner_version" ON "memberships";
                DROP FUNCTION IF EXISTS validate_db01_owner_change();
                DROP FUNCTION IF EXISTS touch_db01_owner_version(uuid);
                """);

            migrationBuilder.DropTable(
                name: "audit_events");

            migrationBuilder.DropTable(
                name: "financial_entries");

            migrationBuilder.DropTable(
                name: "memberships");

            migrationBuilder.DropTable(
                name: "game_participants");

            migrationBuilder.DropTable(
                name: "games");

            migrationBuilder.DropTable(
                name: "profiles");

            migrationBuilder.DropTable(
                name: "poker_groups");

            migrationBuilder.DropTable(
                name: "user_accounts");
        }
    }
}
