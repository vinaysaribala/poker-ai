# Database design

## Status

This is a proposed logical model, not an approved schema or migration. The existing app stores whole JSON arrays locally and has no API/database schema to migrate directly. Confirm financial semantics before choosing final constraints.

## Proposed logical entities

| Entity | Purpose | Important relationships / constraints |
|---|---|---|
| `UserAccount` | Authenticated principal mapping | External identity subject; no credentials stored in application DB |
| `Household` / `Membership` | Proposed ownership and sharing boundary | Owner/member roles; subject to identity and tenancy decision |
| `Profile` | Player/contact display data | Optional contact fields; consent/preferences separated or explicitly modeled |
| `Game` | Session lifecycle and approved settings | Owner/household, date, state, currency/config, concurrency version |
| `GameParticipant` | Profile's participation in a game | Unique `(GameId, ProfileId)`; host and lifecycle flags |
| `FinancialEntry` | Append-oriented buy-in, return, expense, or adjustment | Typed entry, participant, amount/quantity, unit, actor, timestamp, idempotency reference |
| `SettlementProposal` | Suggested transfer set | Algorithm/ruleset version, source game version, status and creator |
| `SettlementTransfer` | Individual payer-to-payee transfer | Positive amount, currency, participants, proposal/confirmation linkage |
| `AuditEvent` | Traceable state-change record | Actor, operation, resource, time, correlation/version; minimized payload |
| `ConsentRecord` | Purpose-specific consent history | Subject, purpose, decision, time, revocation and retention metadata |
| `TrainingAsset` | Optional consented training sample metadata | Storage pointer, labels/version, consent linkage, retention/deletion state |

Names are provisional. A normalized ledger with derived balances is recommended over trusting client-submitted balance fields, but transaction definitions must be approved.

## Relationships

```mermaid
erDiagram
  HOUSEHOLD ||--o{ MEMBERSHIP : includes
  USER_ACCOUNT ||--o{ MEMBERSHIP : has
  HOUSEHOLD ||--o{ PROFILE : owns
  HOUSEHOLD ||--o{ GAME : owns
  GAME ||--o{ GAME_PARTICIPANT : contains
  PROFILE ||--o{ GAME_PARTICIPANT : participates
  GAME_PARTICIPANT ||--o{ FINANCIAL_ENTRY : has
  GAME ||--o{ SETTLEMENT_PROPOSAL : proposes
  SETTLEMENT_PROPOSAL ||--|{ SETTLEMENT_TRANSFER : includes
  PROFILE ||--o{ SETTLEMENT_TRANSFER : pays_or_receives
  USER_ACCOUNT ||--o{ AUDIT_EVENT : performs
  PROFILE ||--o{ CONSENT_RECORD : subject
  CONSENT_RECORD ||--o{ TRAINING_ASSET : authorizes
```

## Data types and integrity proposals

- Use PostgreSQL `numeric`/EF Core `decimal` for monetary values; never binary floating point for money. Confirm scale and currency model before setting precision.
- Store chip counts and fractional buy-in quantities using an explicit numeric type and unit; don't conflate chips, buy-in units, and currency.
- Consider storing currency as an ISO currency code per game/transfer, subject to owner approval.
- Use UTC timestamps for instants, plus explicit local game date/time/time zone semantics where needed.
- Enforce foreign keys, unique participant membership, positive transfer amounts, valid state transitions, and resource ownership.
- Keep derived balances reproducible from entries; expose a ruleset version for historical interpretation.
- Apply optimistic concurrency via a game version/row version and unique idempotency keys for mutating commands.
- Avoid cascade deletion of financial history. Define archival, anonymization, and correction behavior first.

## EF Core and migration practices

- Use explicit configuration classes per module and reviewed migrations.
- Never edit a deployed schema outside migrations.
- Test upgrades from an empty database and representative prior migration snapshots.
- Use transactional writes for related entries and settlement confirmation.
- Seed only synthetic reference data; no real players or balances.
- Backups and restore objectives are part of operations design, not a substitute for logical audit history.

## Privacy and retention

Keep contact fields optional until needed, scope them to authorized users, and avoid returning them in unrelated APIs. Store training media outside the relational database only after explicit consent. Link each retained image to a purpose, consent record, access policy, retention deadline, and deletion workflow. Default image processing is transient.

## Decisions requiring approval

Ledger event taxonomy; whether edits append reversals or mutate records; decimal precision and rounding; multi-currency behavior; game ownership/household design; history retention; right-to-delete/anonymization; migration/import strategy; and retention of voice transcripts or CV metadata.
