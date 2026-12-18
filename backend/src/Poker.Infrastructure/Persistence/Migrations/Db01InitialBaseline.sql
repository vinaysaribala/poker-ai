CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE poker_groups (
        "Id" uuid NOT NULL,
        "Name" character varying(100) NOT NULL,
        "CurrencyCode" character varying(3) NOT NULL,
        "TimeZoneId" character varying(64) NOT NULL,
        "IsArchived" boolean NOT NULL,
        "OwnerVersion" bigint NOT NULL DEFAULT 1,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_poker_groups" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_poker_groups_currency" CHECK ("CurrencyCode" IN ('USD', 'INR'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE user_accounts (
        "Id" uuid NOT NULL,
        "Issuer" character varying(512) NOT NULL,
        "Subject" character varying(512) NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_user_accounts" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE games (
        "Id" uuid NOT NULL,
        "GroupId" uuid NOT NULL,
        "CurrencyCode" character varying(3) NOT NULL,
        "TimeZoneId" character varying(64) NOT NULL,
        "State" integer NOT NULL,
        "BuyInAmount" numeric NOT NULL,
        "PointsPerBuyIn" bigint NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "RowVersion" bigint NOT NULL,
        CONSTRAINT "PK_games" PRIMARY KEY ("Id"),
        CONSTRAINT "AK_games_Id_GroupId" UNIQUE ("Id", "GroupId"),
        CONSTRAINT "CK_games_buy_in" CHECK ("BuyInAmount" >= 0.01 AND "BuyInAmount" <= 100000 AND scale("BuyInAmount") <= 2),
        CONSTRAINT "CK_games_currency" CHECK ("CurrencyCode" IN ('USD', 'INR')),
        CONSTRAINT "CK_games_points" CHECK ("PointsPerBuyIn" > 0 AND "PointsPerBuyIn" <= 1000000 AND ("PointsPerBuyIn" % 2) = 0),
        CONSTRAINT "FK_games_poker_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES poker_groups ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE audit_events (
        "Id" uuid NOT NULL,
        "ActorAccountId" uuid,
        "TargetGroupId" uuid,
        "Operation" character varying(100) NOT NULL,
        "Target" character varying(200) NOT NULL,
        "OccurredAt" timestamp with time zone NOT NULL,
        "CorrelationId" character varying(128) NOT NULL,
        "ResourceVersion" bigint,
        "PayloadFingerprint" character varying(128),
        CONSTRAINT "PK_audit_events" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_audit_events_poker_groups_TargetGroupId" FOREIGN KEY ("TargetGroupId") REFERENCES poker_groups ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_audit_events_user_accounts_ActorAccountId" FOREIGN KEY ("ActorAccountId") REFERENCES user_accounts ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE memberships (
        "Id" uuid NOT NULL,
        "GroupId" uuid NOT NULL,
        "AccountId" uuid NOT NULL,
        "Role" integer NOT NULL,
        CONSTRAINT "PK_memberships" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_memberships_poker_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES poker_groups ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_memberships_user_accounts_AccountId" FOREIGN KEY ("AccountId") REFERENCES user_accounts ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE profiles (
        "Id" uuid NOT NULL,
        "GroupId" uuid NOT NULL,
        "AccountId" uuid,
        "DisplayName" character varying(100) NOT NULL,
        CONSTRAINT "PK_profiles" PRIMARY KEY ("Id"),
        CONSTRAINT "AK_profiles_Id_GroupId" UNIQUE ("Id", "GroupId"),
        CONSTRAINT "FK_profiles_poker_groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES poker_groups ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_profiles_user_accounts_AccountId" FOREIGN KEY ("AccountId") REFERENCES user_accounts ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE game_participants (
        "Id" uuid NOT NULL,
        "GameId" uuid NOT NULL,
        "ProfileId" uuid NOT NULL,
        "GroupId" uuid NOT NULL,
        "JoinOrder" integer NOT NULL,
        "IsHost" boolean NOT NULL,
        CONSTRAINT "PK_game_participants" PRIMARY KEY ("Id"),
        CONSTRAINT "AK_game_participants_Id_GameId" UNIQUE ("Id", "GameId"),
        CONSTRAINT "FK_game_participants_games_GameId_GroupId" FOREIGN KEY ("GameId", "GroupId") REFERENCES games ("Id", "GroupId") ON DELETE RESTRICT,
        CONSTRAINT "FK_game_participants_profiles_ProfileId_GroupId" FOREIGN KEY ("ProfileId", "GroupId") REFERENCES profiles ("Id", "GroupId") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE TABLE financial_entries (
        "Id" uuid NOT NULL,
        "GameId" uuid NOT NULL,
        "ParticipantId" uuid NOT NULL,
        "EntryType" integer NOT NULL,
        "MinorUnitAmount" numeric NOT NULL,
        "PointQuantity" bigint NOT NULL,
        "IdempotencyKey" character varying(128) NOT NULL,
        "CorrelationId" character varying(128) NOT NULL,
        "ActorAccountId" uuid NOT NULL,
        "RecordedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_financial_entries" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_financial_entries_minor_unit_amount" CHECK ("MinorUnitAmount" BETWEEN -9999999999999999 AND 9999999999999999 AND scale("MinorUnitAmount") = 0),
        CONSTRAINT "FK_financial_entries_game_participants_ParticipantId_GameId" FOREIGN KEY ("ParticipantId", "GameId") REFERENCES game_participants ("Id", "GameId") ON DELETE RESTRICT,
        CONSTRAINT "FK_financial_entries_games_GameId" FOREIGN KEY ("GameId") REFERENCES games ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_financial_entries_user_accounts_ActorAccountId" FOREIGN KEY ("ActorAccountId") REFERENCES user_accounts ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_audit_events_ActorAccountId" ON audit_events ("ActorAccountId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_audit_events_CorrelationId" ON audit_events ("CorrelationId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_audit_events_TargetGroupId_OccurredAt" ON audit_events ("TargetGroupId", "OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_financial_entries_ActorAccountId_IdempotencyKey" ON financial_entries ("ActorAccountId", "IdempotencyKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_financial_entries_GameId_ParticipantId_RecordedAt" ON financial_entries ("GameId", "ParticipantId", "RecordedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_financial_entries_ParticipantId_GameId" ON financial_entries ("ParticipantId", "GameId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_game_participants_GameId_GroupId" ON game_participants ("GameId", "GroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_game_participants_GameId_JoinOrder" ON game_participants ("GameId", "JoinOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_game_participants_GameId_ProfileId" ON game_participants ("GameId", "ProfileId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_game_participants_ProfileId_GroupId" ON game_participants ("ProfileId", "GroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_games_GroupId_StartedAt_Id" ON games ("GroupId", "StartedAt", "Id");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_games_GroupId_State" ON games ("GroupId", "State");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_memberships_AccountId" ON memberships ("AccountId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_memberships_GroupId" ON memberships ("GroupId") WHERE "Role" = 2;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_memberships_GroupId_AccountId" ON memberships ("GroupId", "AccountId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_poker_groups_IsArchived_CreatedAt" ON poker_groups ("IsArchived", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_profiles_AccountId" ON profiles ("AccountId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE INDEX "IX_profiles_GroupId" ON profiles ("GroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_profiles_GroupId_AccountId" ON profiles ("GroupId", "AccountId") WHERE "AccountId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    CREATE UNIQUE INDEX "IX_user_accounts_Issuer_Subject" ON user_accounts ("Issuer", "Subject");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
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
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217224408_Db01InitialBaseline') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261217224408_Db01InitialBaseline', '10.0.13');
    END IF;
END $EF$;
COMMIT;
