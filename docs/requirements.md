# Product requirements

The [decision register](decision-register.md) defines approved behavior. [Open questions](open-questions.md) identify remaining policy. Acceptance examples below are proposed tests. No implementation exists yet.

## Release boundary

D065–D075 and D079–D080 establish an online responsive web MVP for private use. Start fresh. Include groups, configurable defaults, invitations, authenticated access, real-time updates, financial workflows, history, statistics and manual settlement sharing. Design for future public use. Shared API contracts support Android then iOS later.

## Core workflows

| ID | Required behavior | Decisions |
|---|---|---|
| FR-01 | Organizers create and maintain profiles without requiring accounts, email addresses or mobile numbers. Later registration links history by secure invitation or approved claim. Resolve competing claims under D128 and preserve shared records under FR-25. | D042, D044, D148 |
| FR-02 | Respect player preferences and consent for each destination. Minimize contact data. | D032–D034 |
| FR-03 | Support passwordless email codes, Google and personal Microsoft accounts. Work/school federation is deferred. Apply D147 to sign-in linking and recovery. Isolate groups and configure Owner, Organizer and Player permissions. To claim a profile, verify either its email address or its mobile number and obtain that group's owner approval. Players can view the entire game they participate in, read-only. Keep cross-game statistics personal by default. | D043–D050, D073–D074, D146–D148 |
| FR-04 | Create immediate games with group defaults, optional host and zero or more participants. Default to USD, 10 per 200 points, configurable per game for buy-in settings. Lock both settings after first buy-in subject to D100. Use one currency per game without FX. Store UTC instants and display in the group zone initialized from creator device. | D001–D002, D010, D077–D080 |
| FR-05 | Default to one editable initial buy-in. Record whole and half increments as timestamped transactions. Accept points or equivalent returns, preserve exact quantities and require explicit zero. | D003–D009 |
| FR-06 | Derive authoritative results on the server under versioned rules. Reconcile points and round only final monetary results. Block unresolved differences. | D005, D020–D025 |
| FR-07 | Generate automatic, custom or hybrid instructions. Minimize additional allocations under D112. Break ties by fewer consolidated instructions, then original joining order. Cap each custom instruction at both remaining balances. | D026–D029, D112–D114, D145 |
| FR-08 | Organizer reviews every transfer before explicit confirmation finalizes the game. Payments are outside MVP. | D028–D030, D035 |
| FR-09 | Invalidate stale previews and preserve valid manual instructions except for full resets under D098–D099. Prevent duplicate effects and reject stale edits. | D031, D051 |
| FR-10 | Reopen with reason, preserve earlier versions and supersede on reconfirmation. Delete only games with no financial transactions. Archive others. | D036–D038 |
| FR-11 | Show original poker result, signed adjustments and corrected result together. Exclude expenses. Include every filter and metric in D040–D041, including ROI, streaks and charts. | D039–D041, D143–D144 |
| FR-12 | Deliver authorized changes automatically and resynchronize after disconnects. | D050–D051 |
| FR-13 | Offer individual or group formatted summaries for manual sharing within permissions and consent. On revision prepare superseding instructions for all participants. Defer automated channel delivery. | D032–D034, D037, D072 |
| FR-19 | Allow late joins, early returns with final settlement, rejoining with full chip restoration and optional additional purchases, and pre-settlement removal with automatic audited reversals. | D011–D014 |
| FR-20 | Record amount, description and payer per expense. Split equally over selected players, using game defaults or item overrides. Always include the payer once. Other hosts are optional. Allocate remaining cents consistently. Reimburse actual spending. Audit changes until confirmation. | D015–D022 |
| FR-21 | Assign discrepancies to specific players with mandatory reasons and audit history. Show poker, one net expense line, separate adjustment and final net. | D021–D025 |
| FR-22 | Support multiple groups, email invitations, links and QR codes with configurable membership approval under D129. Only the group owner can approve profile claims. Players cannot record game entries or submit self-entry requests, regardless of legacy settings. Ownership transfer requires registered recipient acceptance and audit. | D046–D049, D075–D076, D129, D148 |
| FR-25 | Support leaving, account deletion, ownerless archival, personal CSV export and verified accountless requests under [privacy controls](security-design.md). | D133–D139 |
| FR-26 | Apply category retention through cleanup and recovery, including consent withdrawal for later training. | D062, D140–D142 |

## MVP rules and exceptions

These rules qualify the workflows above. Follow the [calculation sequence](low-level-design.md), [access matrix](decision-register.md#d126--default-group-permissions-q10-a) and [acceptance checks](testing-strategy.md).

### Game setup and entries · FR-04–06, FR-19

- D077–D087, D130–D131, D142. Start with configurable USD 10, 200 points, one initial buy-in, half and whole increments and no organizer cap. Support USD and INR at two decimals. A currency change requires a new amount and applies only to new games. Default host to the creating organizer if participating. Any participant can host or the host can be unset. Hosting grants no privileges or reimbursement.
- Require a positive even points ratio. Returned whole points are authoritative. Accept decimal buy-ins as returns only when conversion yields whole points. Mark repeating displays approximate. Never feed display rounding back into calculations.
- Apply the [inclusive safety limits](decision-register.md#d085--technical-numeric-safety-limits-q02-e) even without a game cap. Reject overflow atomically. Only valid purchases consume capacity. Reversal restores capacity once. Leaving and returning chips do not.
- D100. Unlock amount and ratio only in never-finalized games with every purchase reversed and no active returns, expenses, adjustments or instructions. Retain old settings and lock again at the next purchase.

### Expenses and participation · FR-09, FR-19–21

- D090–D096. Split each item in minor units. Give leftover units to distinct contributors in original joining order. Changing defaults recalculates dependent items and preserves overrides. Include the payer once in both cases. Require nonempty splits and forbid clearing defaults while referenced. Audit changes and invalidate previews.
- D097–D099. An early return leaves participation intact. Rejoining restores surrendered points, reverses that return and its linked adjustments only, preserves expense selections and joining order, and requires a new return. Additional purchases are separate.
- Removal reverses the player's entries including entire expenses paid by them. Redistribute other affected items at full cost among remaining contributors including the payer. Both removal and rejoin cancel **all** current automatic and custom instructions, preserving prior versions and audit history.

### Reconciliation and settlement · FR-06–10, FR-21

D088–D089 and D101–D115 require manual review, reasoned whole-point corrections, a separate confirmation for Auto Adjust and full reconciliation. Deduct only from current winners and credit only current losers, stopping at break-even. Use the [deterministic calculation rules](low-level-design.md) for proportions, currency rounding and optimization. Require at least two participants for preview and confirmation. Keep conflicting custom lines visible and block confirmation until corrected.

D116 and D132 require read-only archival with actor and time. Restore the exact previous lifecycle state. After reconfirmation show the revision time, new and superseded versions, complete authorized instructions and a prominent warning to check earlier payments before acting. Apply the warning in manual summaries too.

### Reporting · FR-11

D117–D122 and D142 include all finalized games by default with archived-only and unarchived-only filters. Exclude reopened games until reconfirmed, then count the corrected result once. Sort by original UTC game start then stable game ID. Use Monday–Sunday weeks in group time and preserve historical boundaries after zone changes.

Count break-even separately, include it in games played and reset both streaks. Show current and longest winning and losing streaks. Win percentage is 100 × wins / eligible games. Combine nonfinancial counts across currencies. Separate all monetary metrics and charts by original currency. Overall ROI per currency is 100 × total poker profit or loss on the selected basis / total unreversed purchase value. Always exclude expenses. D143 adds corrected profit or loss alongside the original in history and personal CSV. D144 defaults to corrected results including active adjustments. Switching to original excludes adjustments. Apply the selection consistently to ROI, wins, losses, break-even counts, winning percentage, streaks, averages, extremes and charts.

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

## Non-functional requirements

D142 sets engineering targets for validation. WCAG conformance and future ML packaging remain design goals. Support the latest two major versions of Chrome, Edge, Safari and Firefox.

- **NFR-01 Security:** enforce authentication/authorization on API and real-time channels; protect secrets, personal data, and financial records.
- **NFR-02 Correctness:** use decimal/fixed-point money values and explicit units; enforce invariants and concurrency protections at the server.
- **NFR-03 Privacy:** minimize collection and retention. Camera images are transient by default; retain only explicitly consented training samples under a defined retention/deletion policy.
- **NFR-04 Reliability:** make writes durable and observable; target 99.5% monthly availability, 15-minute recovery point and four-hour recovery time with 14-day backups.
- **NFR-05 Accessibility:** target WCAG 2.2 AA for web and equivalent accessible semantics on native clients.
- **NFR-06 Performance:** test 10 concurrent games of 30 players each. Target P95 reads below 300 ms and writes below 500 ms, settlement under one second and live updates under two seconds. Set future inference targets separately.
- **NFR-07 Portability:** use containers for API and ML workloads and Terraform for repeatable Azure environments; avoid cloud-specific coupling where it adds no value.
- **NFR-08 Auditability:** record actor, operation, target, time, and correlation/version data for financial state changes without logging secrets or unnecessary personal content.

## Acceptance examples

1. With 200 points per buy-in, 237 points remains exactly 1.185 units. Missing returns block finalization. Explicit zero counts as recorded.
2. Rejoining after returning 350 points restores 350. One additional purchase adds 200, so the player resumes with 550 and needs a fresh return.
3. A $100 expense split three ways produces $33.34, $33.33 and $33.33 in the approved order. Expense shares and reimbursements net to zero.
4. A +$50 poker result, −$15 net expenses and −$2 adjustment display +$33 net. History shows +$50 original, −$2 adjustment and +$48 corrected.
5. Every confirmed transfer is positive and reconciles individual residuals exactly. A changed version requires fresh review. Retry cannot duplicate the effect.
6. A player with default settings cannot see another player’s private records via API, events, reports or share previews.
7. Revised instructions identify the superseded version. No payment status is inferred from confirmation or sharing.

See [test coverage](testing-strategy.md) and [release gates](../PLANS.md).
