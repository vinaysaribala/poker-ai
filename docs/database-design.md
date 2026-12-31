# Database design

## Status

The logical model remains a proposal; implemented schema subsets are identified explicitly below. The existing app stores whole JSON arrays locally and has no API/database schema to migrate directly. Apply D081–D142 to the physical schema and migration tests.

## ADJ-01 replay overflow

Migration `20261230230018_Adj01AutoAdjustmentReplayOverflow` adds nullable
Auto Adjust replay storage to `financial_commands`. Normal results retain their
32,768-character limit; larger compact Auto Adjust receipts use the dedicated
column and a constrained marker. A downgrade refuses to discard overflow
receipts. Applying the migration to an application database requires separate
approval; disposable test databases are not application migration evidence.

## AUTH-04 local upgrade

`20261230002249_Auth04OwnershipTransfers` adds request states, group and
account references, expiry and an owner-version snapshot. Acceptance locks the
group, rechecks actors and eligibility, changes both roles, records audit and
realtime events in one transaction, and supersedes competing pending requests.
The deferred one-owner invariant remains in force. The downgrade is disabled
to preserve history. Applying it to an application database requires separate
approval; disposable test databases are not application migration evidence.

## AUTH-07 local upgrade

Migration `20261229174958_Auth07ProfileClaims` adds protected optional profile
contacts, a protected group code with a lookup hash and `profile_claims`.
A filtered unique index permits one pending case per group and account.
A group lock serializes proof submission, contact edits and owner decisions.
Approval updates the existing profile, membership, audit and outbox in one
transaction without rewriting financial entries. Closed proofs lose their
protected payload. Production retention and provider validation remain gated.

Forward migration `20261229213519_Auth07ClaimIssuanceKind` distinguishes
challenge issuances from decision rows, including closed rows. It classifies
existing decisions from their transactional request audit, rejects inconsistent
unambiguous history, and enforces the type on future writes. Its downgrade is
disabled. Applying this migration to an application database requires separate
approval; tests use disposable databases.

The upgrade normalizes legacy entry modes and advances affected settings
versions. Triggers prevent legacy writes from restoring self-entry or approving
old profile requests. The current migration refuses every AUTH-07 downgrade,
including on an empty database, so those guards and claim history remain intact.
Older migration binaries still contain the unsafe downgrade and must not be used.
Do not run older API binaries against upgraded data. Keep a verified backup and
use a forward correction or a separately reviewed recovery procedure.

## AUTH-03 implemented local schema

Migration `20261227201604_Auth03LocalInvitations` adds a group email-approval
flag, `invitations`, account-bound `invitation_requests` and a protected
`invitation_emails` capture queue. Unique token hashes and invitation/account
requests prevent duplicates; composite invitation/group and profile/group foreign
keys prevent cross-group references. Approval locks the group and rechecks the
profile before committing membership, an optional claim, audit and realtime
invalidation. Delete behavior is restrictive, not cascading.

Addresses and queued secrets are Data Protection ciphertext; redemption keeps
only token hashes. Successful local capture clears the queued protected payload
and records `CapturedAt`; failure retains it with retry metadata. Capture is not
external delivery. A downgrade fails when invitation history exists instead of
silently discarding it. Application of this migration to the shared application
database requires separate approval. Automated retention/deletion remains
unimplemented; see [AUTH-03 evidence](progress.md#auth-03-local-only-implementation-evidence).

## Proposed logical entities

| Entity | Purpose | Important relationships / constraints |
|---|---|---|
| `UserAccount` | Authenticated principal mapping | External identity subject; no credentials stored in application DB |
| `PokerGroup` / `Membership` | Proposed ownership and sharing boundary | One owner while active, configurable organizers and players |
| `Profile` | Player/contact display data | Optional contact fields; consent/preferences separated or explicitly modeled |
| `Game` | Session lifecycle and approved settings | Group, date, state, currency/config, concurrency version |
| `GameParticipant` | Profile's participation in a game | Unique `(GameId, ProfileId)`; host and lifecycle flags |
| `FinancialEntry` | Append-oriented buy-in, return, expense, or adjustment | Typed entry, participant, amount/quantity, unit, actor, timestamp, idempotency reference |
| `SettlementProposal` | Suggested transfer set | Algorithm/ruleset version, source game version, status and creator |
| `SettlementTransfer` | Individual payer-to-payee transfer | Positive amount, currency, participants, proposal/confirmation linkage |
| `AuditEvent` | Traceable state-change record | Actor, operation, resource, time, correlation/version; minimized payload |
| `ConsentRecord` | Purpose-specific consent history | Subject, purpose, decision, time, revocation and retention metadata |
| `TrainingAsset` | Optional consented training sample metadata | Storage pointer, labels/version, consent linkage, retention/deletion state |

Names are provisional. TECH-02–04 require PostgreSQL, EF Core, a transactional ledger and server-derived balances.

## Relationships

```mermaid
erDiagram
  POKER_GROUP ||--o{ MEMBERSHIP : includes
  USER_ACCOUNT ||--o{ MEMBERSHIP : has
  POKER_GROUP ||--o{ PROFILE : owns
  POKER_GROUP ||--o{ GAME : owns
  GAME ||--o{ GAME_PARTICIPANT : contains
  PROFILE ||--o{ GAME_PARTICIPANT : participates
  GAME_PARTICIPANT ||--o{ FINANCIAL_ENTRY : has
  GAME ||--o{ SETTLEMENT_PROPOSAL : proposes
  SETTLEMENT_PROPOSAL ||--o{ SETTLEMENT_TRANSFER : includes
  GAME_PARTICIPANT ||--o{ SETTLEMENT_TRANSFER : pays
  GAME_PARTICIPANT ||--o{ SETTLEMENT_TRANSFER : receives
  USER_ACCOUNT o|--o{ AUDIT_EVENT : performs
  PROFILE o|--o{ CONSENT_RECORD : subject
  USER_ACCOUNT o|--o{ CONSENT_RECORD : grants
  CONSENT_RECORD ||--o{ TRAINING_ASSET : authorizes
```

## Data types and integrity proposals

- Use PostgreSQL `numeric`/EF Core `decimal` for monetary values; never binary floating point for money. Validate USD and INR at scale two. Allow future scale zero or three by currency configuration.
- Store whole points in 64-bit integers and half-purchase increments exactly. Enforce D085 inclusive limits with checked intermediate arithmetic.
- Use one game currency. ISO currency codes are proposed for games and transfers.
- Use UTC timestamps for instants, plus explicit local game date/time/time zone semantics where needed.
- Enforce foreign keys, unique participant membership, positive transfer amounts, valid state transitions, and resource ownership.
- Keep derived balances reproducible from entries; expose a ruleset version for historical interpretation.
- Apply optimistic concurrency via a game version/row version and unique idempotency keys for mutating commands.
- Avoid cascade deletion of financial history. Apply D132–D141 and the [retention schedule](security-design.md).

## History constraints

- Keep immutable join order, original UTC start, historical reporting zone, cap and setting revisions. Archive as a read-only overlay. Preserve prior lifecycle and an ever-finalized marker for D100.
- Distinguish inherited expense selections from overrides. Enforce unique contributors including the payer. Link each correction to its source where applicable and forbid double reversal. Keep adjustment reasons, exact allocation inputs and rounding recipients.
- Link many underlying allocations to one instruction unique by version, currency, payer and recipient. Cancel the entire current set on D098–D099. Derive reports from the latest eligible finalized version only.
- Track invitation and request expiry separately, ownership acceptance, claim disputes, permissions, consent and revocation. Allow historical audit references to survive account deletion without retaining login identifiers.

## EF Core and migration practices

- Use explicit configuration classes per module and reviewed migrations.
- Never edit a deployed schema outside migrations.
- Test upgrades from an empty database and representative prior migration snapshots.
- Use transactional writes for related entries and settlement confirmation.
- Seed only synthetic reference data; no real players or balances.
- Backups and restore objectives are part of operations design, not a substitute for logical audit history.

## DB-01 baseline

The initial EF Core migration creates:

- `user_accounts`, `poker_groups`, `profiles` and `memberships`;
- `games`, `game_participants`, `financial_entries` and `audit_events`;
- foreign keys, group ownership and unique participant/membership constraints;
- exact numeric currency precision, positive game ratios and optimistic game versions;
- idempotency and group/time indexes for baseline command and query isolation.
- composite game/profile/participant foreign keys prevent cross-group and
  cross-game references;
- group ownership is derived exclusively from one `Membership.Role = Owner`
  record per active group; the ownerless archive exception remains valid;
- database owner consistency, USD/INR currency checks, even-point ratio limits,
  two-decimal buy-in validation and explicit game row versions.
- ownership changes advance both source/destination `OwnerVersion` values on
  moves and one affected version for delete/insert/archive operations;
  EF reloads affected group entities after membership writes.

The migration is versioned with EF Core and has an idempotent SQL script at
[Db01InitialBaseline.sql](../backend/src/Poker.Infrastructure/Persistence/Migrations/Db01InitialBaseline.sql).
Use the local tool manifest for migrations:

```powershell
dotnet tool run dotnet-ef migrations add <MigrationName> `
  --project backend/src/Poker.Infrastructure/Poker.Infrastructure.csproj `
  --startup-project backend/src/Poker.Api/Poker.Api.csproj `
  --context PokerDbContext
dotnet tool run dotnet-ef migrations script 0 Db01InitialBaseline `
  --project backend/src/Poker.Infrastructure/Poker.Infrastructure.csproj `
  --startup-project backend/src/Poker.Api/Poker.Api.csproj `
  --context PokerDbContext `
  --idempotent
```

Apply migrations only through EF migration commands or reviewed SQL. Do not
manually edit deployed schema or seed real player data. Rollback to `0` is
supported by the baseline migration in a disposable database only; production
destructive rollback is a separately reviewed operation.

## REAL-01 realtime persistence extension

The `Real01Realtime` migration adds a monotonic `RealtimeVersion` to
`poker_groups` and a `realtime_outbox` table. Each outbox row contains an event
ID, group ID, resource type and optional resource ID, group/resource versions,
and creation time; it contains no profile or financial details. Group, game
and membership mutations add the notification row in the same database
transaction as the state change.

The API dispatcher publishes pending rows through application-hosted SignalR
and removes them after successful delivery. A process failure after sending but
before deletion can produce a duplicate, so event IDs/versions identify
notifications and clients refetch authoritative REST state rather than
applying event payloads as state. The migration and dispatcher do not establish
multi-instance coordination or production retention/monitoring behavior.

## TXN-01 financial command foundation

`Txn01FinancialCommands` adds scoped command keys, request fingerprints,
stored results and links from financial entries to commands. The transaction
reauthorizes before replay, advances the game version conditionally, appends
entries and audit, and records the result and realtime outbox before commit.
The game version is the invalidation token; settlement proposals do not yet
exist and their version checks remain future work.
New financial writes require an active game; authorized retries may return an
already committed result after archival. Reversal commands are unsupported
until original-entry linkage can be validated.

The command executor is a server-side foundation, not a financial API. Its
trusted handlers must reauthorize every affected resource on replay, validate
domain rules, fingerprint every effect-relevant request field using stable
versioned request/result contracts, and stage only
ledger entries without saving, publishing or making external calls. A fresh
database context is required. Realtime delivery remains at-least-once.

Existing unlinked entries retain their original actor/key uniqueness. A legacy
key cannot be reused by a new command. New entries link to their command and
may share its key within that command or across game scopes. Downgrading after
such entries exist may fail because the old unique index cannot represent them;
the failed PostgreSQL migration rolls back. Do not delete financial history to
force a downgrade; recovery requires a separately reviewed plan.

## Buy-in precision (LED-01)

Game.BuyInCapHalves stores the optional participant limit in half-buy-ins.
For a BuyIn, twice MinorUnitAmount plus one when HasHalfMinorUnit is true
gives the exact number of half-minor units. Existing entries default to
false. Read both fields for monetary amounts. Whole points remain authoritative
for issued totals. The migration refuses a downgrade that would discard
configured caps or fractional amounts.

## Privacy and retention

Keep contact fields optional until needed, scope them to authorized users, and avoid returning them in unrelated APIs. Store training media outside the relational database only after explicit consent. Link each retained image to a purpose, consent record, access policy, retention deadline, and deletion workflow. Default image processing is transient.

## Proposed integrity and history details

- Bind external issuer and subject to an account. Separate group membership from optional profile claims. Record role permissions, invitations, entry requests and ownership transfer acceptance. Enforce one owner per active group with a read-only ownerless archive exception and audit changes (D042–D050, D076).
- Snapshot currency, amount, points ratio, group time zone and relevant defaults per game. Preserve exact quantities and original input units. Add reversal links, reason codes, prior version references and a marker for the first recorded buy-in (D001–D014, D077–D080).
- Store expense items with payer, description, amount and contributor allocations. Preserve ordering and allocated minor units. Store signed adjustments separately. Derive poker-only statistics from eligible versions (D015–D025, D039–D041). Derive both D143 results from the same version, excluding reversed adjustments and avoiding duplicate game rows.
- Scope both endpoints of each transfer to the proposal’s game using composite foreign keys. Require distinct endpoints, version uniqueness and positive amounts. Allow zero transfers when all residuals are zero. Preserve custom origin and supersession history. No paid flag or payment ledger in MVP (D026–D038).
- Persist scoped command keys, payload fingerprints, results and outbox records in the command transaction. Archive games with any financial history, including reversals. No legacy data migration (D069).
- Training assets are future-only. Link consent to the consenting user and purpose, independent of a player profile where needed for standalone scans.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
