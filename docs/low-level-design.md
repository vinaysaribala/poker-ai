# Low-level design

## Backend solution layout proposal

```text
backend/src/
  Poker.Api/                 HTTP, auth policies, SignalR, composition root
  BuildingBlocks/
    Domain/                  IDs, domain events, validation primitives
    Application/             request handling, authorization, transactions
    Infrastructure/          EF Core, migrations, messaging adapters
  Modules/
    Profiles/                profile use cases and persistence mapping
    Games/                   games and participant lifecycle
    Ledger/                  financial entries, balance and settlement rules
    Insights/                statistics queries
    Collaboration/           game-room authorization and events
    Ai/                      command policy, confirmation, provider adapters
    Vision/                  inference adapter and review workflow
    Notifications/            consent-aware delivery
backend/tests/
  Unit/
  Integration/
  Contract/
  Architecture/
```

This is a logical structure, not a command to create this exact project tree. Keep module internals private; modules interact through explicit application contracts/domain events. Avoid a generic shared repository abstraction unless a concrete need is established.

## Dependency direction

```mermaid
flowchart BT
  Domain[Domain model and policies]
  Application[Application use cases]
  Infrastructure[Infrastructure adapters]
  Api[HTTP / SignalR host]
  Clients[Web and mobile]
  Providers[Foundry / Speech / CV / notifications]
  Clients --> Api
  Api --> Application
  Infrastructure --> Application
  Application --> Domain
  Infrastructure --> Domain
  Infrastructure --> Providers
```

Domain and application logic must not depend on UI, EF Core, Azure SDKs, or an AI model. Provider adapters implement application-owned interfaces.

## Financial command flow

```mermaid
sequenceDiagram
  actor U as User
  participant C as Web / native client
  participant A as API
  participant P as Application use case
  participant D as Domain policy
  participant DB as PostgreSQL
  participant H as Realtime publisher
  U->>C: Submit buy-in / return / expense
  C->>A: Authenticated command + idempotency key + version
  A->>P: Authorize resource and validate contract
  P->>D: Apply approved policy
  D-->>P: Result or domain validation errors
  P->>DB: Persist atomically with audit/version and outbox
  DB-->>P: Commit
  P->>H: Dispatch committed outbox event
  A-->>C: Canonical result and new version
  H-->>C: Authorized update or resync notice
```

Settlement computation is a pure deterministic domain operation over a validated snapshot. Persist the proposal separately from confirmation where useful; confirmation rechecks the game version and authorization before recording final transfers. Exact entity/event shape depends on approved accounting policy.

## AI command flow

1. Authenticate user and select an authorized game context.
2. Speech adapter may transcribe audio; present transcript/recognized intent where ambiguity matters.
3. Orchestrator classifies intent and extracts typed arguments using a narrow allowlist.
4. Application layer loads current domain state and validates permissions, units, and target references.
5. Read-only queries may return grounded results. Financial mutations become a preview containing the exact target and values.
6. User confirms; API verifies the confirmation is bound to the preview and current version.
7. Normal domain use case commits the change and emits the same audit/realtime events as a manual action.
8. Return a user-facing result and correlation id; do not expose hidden reasoning or raw provider secrets.

## Error, concurrency, and reliability patterns

- Use stable problem details with field-level validation errors and correlation ids.
- Use optimistic concurrency/version checks on game mutations; stale clients reload before retry.
- Use idempotency keys for retryable financial writes and command confirmations.
- Keep database state and published realtime events consistent with an outbox or equivalent.
- Apply timeouts, bounded retries, and circuit breakers to AI/Speech/CV providers. External provider failure must not partially commit domain state.
- Make every mutation auditable; keep audit payloads minimal and redact contact data and secrets.

## Client architecture

- Web and native clients use TypeScript contracts generated from REST OpenAPI definitions.
- Use TanStack Query for web server data. Keep UI state separate from canonical server state. Avoid duplicated balance/settlement formulas in clients.
- Use a shared design language and accessible components while respecting native interaction conventions.
- Require connectivity in MVP. See D052–D053 for later offline operation.

## Command consistency proposal

For FR-05–FR-10 and FR-19–FR-22, load one authorized game snapshot. Check effective permissions and approval status. In one transaction compare and advance the game version, write entries, reversals, audit, retry result and outbox, and invalidate stale proposals. Publish only committed events. Rejoining reverses the prior return without adding a purchase. Removing a player must account for every affected entry. Apply the [removal and rejoin rules](requirements.md) within that transaction.

## Deterministic settlement sequence

1. Read unreversed purchases, explicit whole-point returns and active adjustments. Reject missing returns, fewer than two participants or unsafe arithmetic (D081–D085, D131). Original poker points equal returned minus issued. Select corrected points by default or original points on request before classifying games, computing streaks and aggregating monetary metrics (D144). For D143 report the original, active signed adjustment sum and their corrected sum before expenses, all from the same eligible version.
2. Compute remaining discrepancy as total issued minus returned minus signed adjustments. For each manual allocation accept a positive whole magnitude and reason. Derive its sign on the server. Limit it to both the outstanding magnitude and the player's remaining corrected gain for deductions or loss for credits. Reject negative adjusted returns. Recheck after every change (D101–D109).
3. After review, preview Auto Adjust using corrected points before expenses. Weight all eligible players by absolute corrected result. Floor each exact proportional magnitude and distribute leftover points by descending fractional remainder then original join order. Apply sign last. Confirm separately with reason and version check. A permitted organizer can reverse another's adjustment with reason after reopening if finalized (D110–D111).
4. Require zero discrepancy. Convert corrected points to exact signed minor units using the purchase ratio and add paid expenses less allocated shares. Preserve rational precision until final allocation. Floor signed balances toward negative infinity. Give one unit each to the largest fractional remainders until the sum is zero, breaking ties by original join order. Audit recipients (D088–D090).
5. Validate custom allocations individually and cumulatively against debt and credit. Report excess and block conflicts without resizing. Apply full resets under D098–D099. Custom mode must cover every residual. For automatic or hybrid completion count participants with nonzero residuals. Through 12 minimize additional transfers exactly. From 13 use deterministic greedy matching. For equally ranked choices, count distinct payer–recipient pairs across custom and automatic allocations in the same version and currency. Prefer fewer pairs, then earlier joining payers and recipients. In greedy mode apply this to tied steps without promising a global minimum (D112–D115, D145).
6. Combine allocations by version, currency, payer and recipient after deduplication. Preserve each origin. Verify every residual is zero and every instruction positive. Require separate organizer review and confirmation at the current version.

## Connectivity

The MVP requires connectivity. Later offline queues retain command identities and source versions, synchronize automatically and expose conflicts to organizers. Offline proposals cannot authorize a final write.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
