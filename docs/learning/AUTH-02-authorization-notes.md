# AUTH-02 authorization notes

## Concepts learned

- Authentication validates the bearer token; authorization separately checks the
  authenticated account's current membership, role, group lifecycle and requested
  operation.
- The stable account key is the validated issuer/subject pair. Email is mutable
  profile data and is not an identity-linking key.
- D126 defaults are represented as explicit domain permissions. A nullable
  organizer-permission override means the approved default set; a custom set is
  validated both by application logic and a PostgreSQL constraint.
- Ownerless archived groups retain reads only for their existing active members.
  Membership mutations lock the group and current membership rows so a concurrent
  leave/revocation cannot authorize a stale write.

## Design trade-offs

JWT bearer validation uses configured OpenID Connect authority metadata, issuer
and audience rather than choosing an identity provider or embedding tenant values.
The API starts without provider configuration but fails closed: it cannot validate
bearer tokens without trusted signing keys and an accepted audience. Runtime
configuration uses `Authentication__Authority`, `Authentication__Issuer` and
`Authentication__Audience`; these are deployment settings, not repository
secrets.

The access response computes allowed operations from persisted membership on each
request instead of caching authorization in the client. Membership commands use a
database transaction and row locks, and write audit events in the same transaction.
Invitation claims, account/profile linking, ownership transfer, group settings UI,
game routes and realtime authorization remain outside AUTH-02.

## Debugging lesson

The migration upgrade test first applies DB-01, inserts a synthetic owner and then
applies AUTH-02. It verifies the old integer role values survive and new columns
receive the approved defaults. Keeping `GroupRole` integer-backed avoids changing
that existing persistence contract; the new player-entry mode has its own explicit
small-integer conversion.

## Validation boundary

PostgreSQL and in-process API tests use synthetic accounts and a test signing
key. They exercise real bearer-token signature, issuer, audience and lifetime
validation through the API, plus route-to-database authorization and revocation.
They do not prove external provider metadata/JWKS retrieval or hosted token
issuance. Production-provider validation is not claimed.

## Completion record

AC-AUTH-02 and TC-AUTH-02 passed local checks and the latest
[independent revalidation](../reviews/AUTH-02-review.md) is Ready with caveats.
The task is complete for the verified local scope, and hosted checks passed on
merged [PR #10](https://github.com/vinaysaribala/poker-ai/pull/10); repository
quality passed on rerun after an initial unrelated web-test failure. Live provider
metadata/JWKS retrieval and production identity behavior remain unverified.
The solution-wide formatter reported CRLF findings in 12 untouched files;
changed AUTH-02 C# files passed targeted formatting checks.
