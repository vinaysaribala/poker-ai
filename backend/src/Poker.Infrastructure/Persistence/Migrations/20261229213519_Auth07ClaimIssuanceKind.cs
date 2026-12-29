using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Poker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Auth07ClaimIssuanceKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsChallenge",
                table: "profile_claims",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE profile_claims AS claim
                SET "IsChallenge" = NOT EXISTS (
                    SELECT 1 FROM audit_events AS audit
                    WHERE audit."Operation" = 'profile.claim.requested'
                      AND audit."Target" = replace(claim."Id"::text, '-', '')
                      AND audit."ActorAccountId" = claim."AccountId"
                      AND audit."TargetGroupId" = claim."GroupId"
                );

                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM profile_claims
                        WHERE ("State" IN ('Challenge', 'Verified', 'Locked') AND NOT "IsChallenge")
                           OR ("State" IN ('Pending', 'Approved', 'Rejected') AND "IsChallenge")
                    ) THEN
                        RAISE EXCEPTION 'Cannot classify profile claim history from its audit records'
                            USING ERRCODE = '23514';
                    END IF;
                END $$;

                ALTER TABLE profile_claims ALTER COLUMN "IsChallenge" DROP DEFAULT;

                CREATE FUNCTION auth07_claim_issuance_kind() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        IF NEW."State" NOT IN ('Challenge', 'Pending') THEN
                            RAISE EXCEPTION 'A profile claim must begin as a challenge or pending decision'
                                USING ERRCODE = '23514';
                        END IF;
                        IF NEW."IsChallenge" IS NULL THEN
                            NEW."IsChallenge" := NEW."State" = 'Challenge';
                        ELSIF NEW."IsChallenge" <> (NEW."State" = 'Challenge') THEN
                            RAISE EXCEPTION 'Profile claim type does not match its initial state'
                                USING ERRCODE = '23514';
                        END IF;
                    ELSIF NEW."IsChallenge" IS DISTINCT FROM OLD."IsChallenge" THEN
                        RAISE EXCEPTION 'Profile claim type cannot be changed'
                            USING ERRCODE = '23514';
                    END IF;

                    IF (NEW."State" IN ('Challenge', 'Verified', 'Locked') AND NOT NEW."IsChallenge")
                        OR (NEW."State" IN ('Pending', 'Approved', 'Rejected') AND NEW."IsChallenge") THEN
                        RAISE EXCEPTION 'Profile claim type does not match its state'
                            USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER auth07_claim_issuance_kind
                BEFORE INSERT OR UPDATE ON profile_claims
                FOR EACH ROW EXECUTE FUNCTION auth07_claim_issuance_kind();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    RAISE EXCEPTION 'AUTH-07 downgrade is disabled; claim-rate protection requires forward recovery'
                        USING ERRCODE = '0A000';
                END $$;
                """);
        }
    }
}
