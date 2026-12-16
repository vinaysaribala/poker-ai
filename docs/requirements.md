# Product requirements

The [decision register](decision-register.md) defines approved behavior. [Open questions](open-questions.md) identify remaining policy. Acceptance examples below are proposed tests. No implementation exists yet.

## Release boundary

D065–D075 and D079–D080 establish an online responsive web MVP for private use. Start fresh. Include groups, configurable defaults, invitations, authenticated access, real-time updates, financial workflows, history, statistics and manual settlement sharing. Design for future public use. Shared API contracts support Android then iOS later.

## Core workflows

| ID | Required behavior | Decisions |
|---|---|---|
| FR-01 | Organizers create and maintain profiles without requiring accounts. Later registration links history by secure invitation or approved claim. Define archive policy before removing referenced profiles. | D042, D044 |
| FR-02 | Respect player preferences and consent for each destination. Minimize contact data. | D032–D034 |
| FR-03 | Support passwordless email codes, Google and Microsoft. Isolate groups and configure Owner, Organizer and Player permissions. Default players to their own activity, instructions and statistics. | D043–D050, D073–D074 |
| FR-04 | Create immediate games with group defaults, host and participants. Default to USD, 10 per 200 points, configurable per game for buy-in settings. Lock both settings after first buy-in. Use one currency per game without FX. Store UTC instants and display in the group zone initialized from creator device. | D001–D002, D010, D077–D080 |
| FR-05 | Default to one editable initial buy-in. Record whole and half increments as timestamped transactions. Accept points or equivalent returns, preserve exact quantities and require explicit zero. | D003–D009 |
| FR-06 | Derive authoritative results on the server under versioned rules. Reconcile points and round only final monetary results. Block unresolved differences. | D005, D020–D025 |
| FR-07 | Generate automatic, custom or hybrid instructions. Prioritize fewer transfers. Cap each custom instruction at both remaining balances. | D026–D029 |
| FR-08 | Organizer reviews every transfer before explicit confirmation finalizes the game. Payments are outside MVP. | D028–D030, D035 |
| FR-09 | Invalidate stale previews and preserve valid manual instructions on recalculation. Prevent duplicate effects and reject stale edits. | D031, D051 |
| FR-10 | Reopen with reason, preserve earlier versions and supersede on reconfirmation. Delete only games with no financial transactions. Archive others. | D036–D038 |
| FR-11 | Report poker-only results. Include every filter and metric in D040–D041, including ROI, streaks and charts. | D039–D041 |
| FR-12 | Deliver authorized changes automatically and resynchronize after disconnects. | D050–D051 |
| FR-13 | Offer individual or group formatted summaries for manual sharing within permissions and consent. On revision prepare superseding instructions for all participants. Defer automated channel delivery. | D032–D034, D037, D072 |
| FR-19 | Allow late joins, early returns with final settlement, rejoining with full chip restoration and optional additional purchases, and pre-settlement removal with automatic audited reversals. | D011–D014 |
| FR-20 | Record amount, description and payer per expense. Split equally over selected players, using game defaults or item overrides. Host is optional in the split. Allocate remaining cents consistently. Reimburse actual spending. Audit changes until confirmation. | D015–D022 |
| FR-21 | Assign discrepancies to specific players with mandatory reasons and audit history. Show poker, one net expense line, separate adjustment and final net. | D021–D025 |
| FR-22 | Support multiple groups, configurable self-entry or approval requests, email invitations, links and QR codes with optional organizer approval. Ownership transfer requires registered recipient acceptance and audit. | D046–D049, D075–D076 |

## Later releases

| ID | Required behavior | Decisions |
|---|---|---|
| FR-14 | Typed and spoken queries, historical insights, management actions and settlement previews. Support both microphone modes, visible text and optional speech output. | D054–D056 |
| FR-15 | Authorize typed tools per action, clarify ambiguous players and preview all actions in a batch together. | D054, D058–D059 |
| FR-16 | Require explicit confirmation of AI financial changes. Allow voice for routine buy-ins, returns and expenses. Require on-screen confirmation for settlements and corrections. | D057–D058 |
| FR-17 | Support photo and live recognition with reviewed counts for buy-ins, returns and standalone counting. Evaluate stack feasibility. | D060–D061, D064 |
| FR-18 | Support custom chip sets, sample-assisted learning, manual correction, revocable training consent, review and deletion. Evaluate and version models. | D061–D063 |
| FR-23 | Queue offline entries, synchronize automatically and route conflicts to organizers. Previews remain provisional until online sync and conflict resolution. | D052–D053, D071 |
| FR-24 | Stage automatic and manual delivery, direct SMS and WhatsApp invitations, scheduling, recurrence, RSVP and templates. Payment tracking remains deferred. | D032–D035, D049, D072, D075, D079–D080 |

## Proposed non-functional requirements

- **NFR-01 Security:** enforce authentication/authorization on API and real-time channels; protect secrets, personal data, and financial records.
- **NFR-02 Correctness:** use decimal/fixed-point money values and explicit units; enforce invariants and concurrency protections at the server.
- **NFR-03 Privacy:** minimize collection and retention. Camera images are transient by default; retain only explicitly consented training samples under a defined retention/deletion policy.
- **NFR-04 Reliability:** make writes durable and observable; define backup, restore, and service recovery objectives before production.
- **NFR-05 Accessibility:** target WCAG 2.2 AA for web and equivalent accessible semantics on native clients.
- **NFR-06 Performance:** establish measured targets for normal API requests, realtime propagation, speech/AI response, and image inference before launch.
- **NFR-07 Portability:** use containers for API and ML workloads and Terraform for repeatable Azure environments; avoid cloud-specific coupling where it adds no value.
- **NFR-08 Auditability:** record actor, operation, target, time, and correlation/version data for financial state changes without logging secrets or unnecessary personal content.

## Acceptance examples

1. With 200 points per buy-in, 237 points remains exactly 1.185 units. Missing returns block finalization. Explicit zero counts as recorded.
2. Rejoining after returning 350 points restores 350. One additional purchase adds 200, so the player resumes with 550 and needs a fresh return.
3. A $100 expense split three ways produces $33.34, $33.33 and $33.33 in the approved order. Expense shares and reimbursements net to zero.
4. A +$50 poker result, −$15 net expenses and −$2 adjustment display +$33 net. Poker statistics show +$50.
5. Every confirmed transfer is positive and reconciles individual residuals exactly. A changed version requires fresh review. Retry cannot duplicate the effect.
6. A player with default settings cannot see another player’s private records via API, events, reports or share previews.
7. Revised instructions identify the superseded version. No payment status is inferred from confirmation or sharing.

See [test coverage](testing-strategy.md) and [release gates](../PLANS.md).
