# Approved product decisions

The owner approved D001–D080 during discovery. IDs match question numbers. Later scope decisions qualify earlier capabilities. Question 81 authorized this documentation update. Implementation and service choices remain proposals unless explicitly selected below.

See [requirements](requirements.md) for acceptance criteria and [open questions](open-questions.md) for unresolved policy. D021 reflects the owner's correction. D035 defers payment tracking even though D028 describes a pending instruction.


## Buy-ins and participation

- **D001** Buy-in amount defaults to $10 and can be changed per game.
- **D002** Points per buy-in default to 200 and can be changed per game.
- **D003** Allow whole and half buy-ins.
- **D004** Accept returned points or equivalent buy-ins and convert automatically in either direction.
- **D005** Preserve exact returns. Round only at final currency conversion.
- **D006** Require explicit zero for a complete loss. Missing returns block settlement.
- **D007** Default a new participant to one buy-in and allow the organizer to change it.
- **D008** Provide +0.5 and +1 buttons. Record each additional buy-in separately with a timestamp.
- **D009** Reverse incorrect buy-ins and preserve the original record and history.
- **D010** Lock amount and points per buy-in after the first recorded buy-in. See D100 for the exception after reversals.
- **D011** Allow new players to join any time before settlement.
- **D012** Record an early departure’s return and include the player in final settlement.
- **D013** On rejoining, restore all previously returned chips, reverse that return with history, allow additional buy-ins and require a fresh return.
- **D014** Allow removal before settlement with automatic reversal of all the player’s financial transactions and preserved audit history.

## Expenses

- **D015** Split the total expense equally among selected contributors only. See D018–D019 for item entry and overrides.
- **D016** Allow the host to be included or excluded like any other contributor.
- **D017** Reimburse multiple payers according to actual spending.
- **D018** Record each expense with description, amount and payer. Derive the total.
- **D019** Use a game-level contributor selection with per-expense overrides.
- **D020** Allocate leftover cents by consistent player order so shares equal the expense.
- **D021** Combine poker and expenses into one settlement. Show one net expense line, with item details in expense history.
- **D022** Allow audited expense additions, edits and removals until settlement confirmation.

## Reconciliation

- **D023** Allow organizers to assign chip discrepancies to specific players with a mandatory reason and audit history.
- **D024** Display adjustments on a separate settlement line.
- **D025** Block settlement until all chip discrepancies are fully resolved.

## Settlement and communication

- **D026** Support automatic, custom and hybrid settlement. Complete the residual automatically in hybrid mode.
- **D027** Prioritize minimizing payment transactions in automatic settlement.
- **D028** Custom transfers are pending instructions. See D035 for payment tracking scope.
- **D029** Limit each custom transfer to both remaining debt and remaining credit.
- **D030** Require complete transfer-list review and explicit organizer confirmation before finalization.
- **D031** Invalidate the preview after financial changes. Recalculate while preserving valid custom transfers. D098 and D099 override preservation when a player rejoins or is removed.
- **D032** Offer individual instructions or a group summary through WhatsApp groups and registered email, SMS or WhatsApp destinations, staged by D072.
- **D033** Support configurable automatic and manual sending, staged by D072.
- **D034** Respect player channel preferences and consent when organizers choose channels.

## History and statistics

- **D035** Defer payment completion, partial payments and outstanding payment tracking. Confirmation finalizes game instructions.
- **D036** Allow organizer reopening with a mandatory reason. Preserve previous versions and audit history and generate revised instructions.
- **D037** Notify all players when re-finalized, marking the previous version superseded. Respect consent and D072.
- **D038** Permanently delete only games without financial transactions. Archive others.
- **D039** Player profit and loss includes poker only, excluding expenses and adjustments. D143 adds a separate corrected result.
- **D040** Filter statistics by date range, player, game, host, week, month, year and all time.
- **D041** Include games played, won and lost, win percentage, buy-ins, returns, average result, ROI, biggest win and loss, streaks and historical charts.

## Accounts and groups

- **D042** Organizers can create accountless profiles. Players can register later for game and statistics access.
- **D043** Support passwordless email codes, Google and Microsoft sign-in.
- **D044** Link existing profiles and history via secure invitations or organizer-approved requests.
- **D045** Organizers can configure group visibility of game activity, settlements and statistics.
- **D046** Allow users to create, organize and join multiple independent groups with separate permissions and histories.
- **D047** Each group has one owner who can appoint additional organizers with configurable permissions.
- **D048** Owners can choose organizer-only entry, player requests requiring approval or direct self-entry for buy-ins and returns.
- **D049** Support invitations via email, SMS, WhatsApp, shareable links and QR codes with configurable organizer approval. See D075.
- **D050** Default player access to their own activity, settlement instructions and statistics.
- **D051** Deliver authorized updates automatically in real time.

## Offline use

- **D052** Support offline entry, automatic synchronization and organizer review of conflicts in the later offline milestone.
- **D053** Allow provisional offline previews. Require online synchronization and resolution of conflicts before confirmation.

## AI and vision

- **D054** Allow authorized AI queries, buy-ins, returns, expenses, game and player management, settlement previews, explanations and historical insights.
- **D055** Support press-and-hold and tap-to-talk with automatic speech-end detection for tap-to-talk.
- **D056** Always display text and let users toggle spoken responses.
- **D057** Allow voice confirmation for routine buy-ins, returns and expenses. Require on-screen confirmation for settlements and financial corrections.
- **D058** Preview multiple AI actions together and obtain one consolidated confirmation.
- **D059** Ask for clarification when player identity is ambiguous. Never guess.
- **D060** Support photos and live scanning of separated chips and stacks where feasible. Require human review.
- **D061** Support predefined and custom chip sets and AI-assisted learning from samples.
- **D062** Retain images for training only with explicit consent. Allow review, revocation and deletion.
- **D063** Allow correction before submission and use corrected examples only with training consent.
- **D064** Support buy-ins, returns and standalone counting with no game mutation in standalone mode.

## Product and release scope

- **D065** Start with personal use among friends and family. Design for future public availability.
- **D066** Deliver responsive web, then Android, then iOS with shared API contracts.
- **D067** Minimize costs with local development, free tiers and on-demand resources. Set a budget from measured usage.
- **D068** Develop locally and deploy incrementally at major milestones using Terraform and GitHub Actions.
- **D069** Start fresh without importing legacy players, games or settlements.
- **D070** Launch the online responsive web core with authentication, groups, permissions, real-time updates, game accounting, settlement, history and statistics. Stage AI, voice, mobile and vision later.
- **D071** Deliver full offline functionality as a dedicated post-MVP milestone.
- **D072** Provide formatted settlement summaries for manual sharing in MVP. Introduce automated channels incrementally later.
- **D073** Include all three D043 sign-in methods in MVP.
- **D074** Include Owner, Organizer and Player roles with configurable financial, game management and visibility permissions in MVP.
- **D075** Include email invitations, links and QR codes with configurable approval in MVP. Defer direct SMS and WhatsApp invitation integration.
- **D076** Transfer group ownership to a registered member only with explicit acceptance and full audit history.
- **D077** Configure group currency, default USD. Use one currency per game without automatic exchange conversion.
- **D078** Configure group time zone, defaulting to the creator’s device zone. Store timestamps in UTC and display in group time.
- **D079** Create immediate games in MVP. Defer scheduling, recurrence, scheduled game invitations and RSVPs.
- **D080** Include configurable group defaults in MVP. Defer reusable templates and copying previous game settings.

## Review decisions

### D081 — Whole chip points (Q02-A)

**Approved · Option A · MVP.** Configure a positive even integer number of points per buy-in. Purchases use half-buy-in increments. Returns must represent nonnegative whole points, whether entered as points or equivalent buy-ins. Reject invalid conversions with an explanation. Never silently round chip quantities.

**Rationale.** Half purchases always issue whole points. Exact reconciliation stays simple without requiring denomination or inventory management in the MVP. At 200 points per buy-in, accept 1.185 units (237 points) and reject 1.002 units (200.4 points).

**Traceability.** FIN-01 and FIN-02, D001–D005 and D061. Affects FR-04–FR-06, FR-17 and NFR-02. Future alignment covers requirements, database, API, UI/UX, ML architecture and testing strategy. Informs Q01 (money), Q05 (adjustments) and Q17 (vision). D082 resolves return input representation.

### D082 — Exact return conversion (Q02-B)

**Approved · Option A · MVP.** Store returned whole points as the source of truth. Derive equivalent buy-ins from the game ratio. Mark repeating decimals as approximate and never use the rounded display value to recalculate points or money. Accept manual decimal buy-ins only when they convert exactly to whole points. Otherwise prompt for points.

**Rationale.** Preserve exact reconciliation without restricting compatible game ratios. At 300 points per buy-in, entering 100 points may display ≈0.3333 buy-ins. Saving unchanged must retain 100 points. Manually entering 0.3333 would yield 99.99 points and must be rejected.

**Traceability.** FIN-01 and FIN-02. Builds on D002, D004, D005 and D081. Affects FR-04–FR-06 and NFR-02. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q01 (money), Q05 (adjustments) and Q17 (vision).

### D083 — Optional per-player buy-in cap (Q02-C)

**Approved · Option B · MVP.** Organizers may set a maximum number of buy-ins per player for a game. The default is unlimited. Reject purchases that would exceed the configured cap. With a cap of 10 and a current total of 9.5, adding 0.5 succeeds and adding 1 fails.

**Rationale.** Preserve existing play by default while allowing groups to enforce their own limits with one optional setting. Numeric safety limits apply independently.

**Traceability.** FIN-01, FUN-03 and SEC-02. Builds on D003, D007–D010, D048, D080 and D081. Affects FR-04, FR-05 and FR-09. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q10 (permissions), Q14 (offline replay) and Q16 (AI commands). D084 resolves reversal handling.

### D084 — Buy-in capacity after reversal (Q02-D)

**Approved · Option A · MVP.** Count only valid, unreversed purchases toward the per-player game cap. An authorized reversal of an incorrect purchase automatically restores its quantity once, without separate approval. Preserve the original purchase and reversal in the audit history. Returning chips or leaving temporarily does not restore capacity.

**Rationale.** Recording errors should not reduce a player’s ability to buy in. With 10 recorded against a cap of 10, reversing one erroneous buy-in leaves 9 counted and 1 available.

**Traceability.** FUN-03, FUN-04 and SEC-02. Builds on D009, D013, D014 and D083. Affects FR-05, FR-09 and FR-19. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q04 (participant changes), Q10 (permissions) and Q14 (offline replay).

### D085 — Technical numeric safety limits (Q02-E)

**Approved · Option A · MVP.** Enforce these fixed, inclusive application limits centrally. Use checked arithmetic for all derived calculations and reject overflow without a partial financial write. A lower game cap still applies. Unlimited under D083 means no organizer-imposed cap.

| Quantity | Maximum |
|---|---:|
| Amount per buy-in | 100,000 game currency units |
| Points per buy-in | 1,000,000 |
| Single purchase | 1,000 buy-ins |
| Cumulative purchases per player per game | 100,000 buy-ins |
| Individual expense | 1,000,000 game currency units |
| Returned points per player | 100,000,000,000 |

**Rationale.** Central bounds keep validation and boundary testing predictable without an administration interface. Aggregate calculations still require independent overflow protection.

**Traceability.** FIN-01, FIN-02 and ARC-03. Builds on D003, D005 and D081–D084. Affects FR-04–FR-06, FR-09 and NFR-02. Future alignment covers requirements, database, API, security and testing strategy. Informs Q01 (currency precision), Q05 (adjustments) and Q16 (AI input validation).

### D086 — Group currency changes (Q02-F)

**Approved · Option A · MVP.** When changing the group currency, the organizer must explicitly enter a new default buy-in amount in that currency. Apply the new defaults only to games created after the change. All existing games, including active, settled and archived games, retain their original currency and buy-in settings. Do not perform exchange-rate conversion.

**Rationale.** Explicit entry prevents unintended reuse of a numeric amount in a different currency and preserves historical financial accuracy. For example, changing a group from USD to INR with a new default of ₹500 leaves an existing $10 game unchanged.

**Traceability.** FIN-01, FIN-09 and FUN-06. Builds on D001, D010, D077, D080 and D085. Affects FR-04, FR-06 and FR-11. Future alignment covers requirements, database, API, UI/UX and testing strategy. Related open decisions are Q01 (supported currencies and precision), Q08 (multi-currency statistics) and Q10 (permissions).

### D087 — Supported currencies and decimal precision (Q01-A)

**Approved · Option C · MVP.** Use an application-defined list of currency codes and decimal scales. Initially enable only USD (default) and INR, both with two decimal places. Design the calculation engine for currencies with zero, two or three decimal places. Use the game currency for monetary validation and display. No automatic exchange-rate conversion.

**Rationale.** A small initial list limits testing and operational overhead while currency-specific precision avoids hardcoding two decimal places throughout the application.

**Traceability.** FIN-01, FIN-02 and FIN-09. Builds on D005, D020, D077, D085 and D086. Affects FR-04, FR-06, FR-07 and NFR-02. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q01-B (rounding), Q03 (expenses) and Q08 (statistics).

### D088 — Largest remainder rounding (Q01-B)

**Approved · Option A · MVP.** Resolve chip discrepancies first. Preserve exact signed balances until final monetary conversion. For a reconciled zero-sum game, express each exact balance in the game currency’s minor units and take its mathematical floor, including for negative balances. Subtract each floor from its exact value to obtain the fractional remainder. Distribute one minor unit per player in descending remainder order until the sum is exactly zero. Break ties using D089. Audit the allocations. Never use rounding to hide a chip discrepancy.

**Rationale.** This preserves the zero sum while minimizing rounding distortion. With three equal winners sharing $10 and one player owing $10, the final credits are $3.34, $3.33 and $3.33. The tie-break determines who receives the extra cent.

**Traceability.** FIN-01, FIN-02 and FIN-04. Builds on D005, D020, D025, D081, D082 and D087. Affects FR-05–FR-07 and NFR-02. Future alignment covers requirements, database, low-level design, API and testing strategy. Related decisions are Q01-C (ties), Q03 (expense allocation), Q05 (adjustments) and Q06 (settlement).

### D089 — Rounding tie-breaking order (Q01-C)

**Approved · Option A · MVP.** When fractional remainders are equal under D088, prioritize the player added to the game earlier. Preserve original joining order across temporary departures and rejoining.

**Rationale.** Original game order makes recalculation predictable and easy to explain even if display names change. Consistently early joiners may benefit more often.

**Traceability.** FIN-01, FIN-02 and FIN-04. Builds on D013 and D088. Affects FR-05–FR-07. Future alignment covers requirements, database, low-level design and testing strategy. Informs Q04 (participant changes) and Q06 (settlement). D090 applies this order to expense contributors.

### D090 — Expense remainder allocation (Q03-A)

**Approved · Option A · MVP.** For each expense, divide the amount equally among its selected contributors in whole currency minor units. Distribute the remainder one unit at a time to distinct contributors in original game joining order, skipping everyone outside that expense’s split. Preserve original order after a temporary departure and rejoin.

**Rationale.** Reusing D089 makes splits reproducible and easy to explain. Earlier contributors may pay an extra unit repeatedly. For a $100 expense shared by three contributors, their shares in joining order are $33.34, $33.33 and $33.33.

**Traceability.** FIN-03 and FIN-10. Builds on D015, D019, D020, D087 and D089. Affects FR-06, FR-20 and FR-21. Future alignment covers requirements, database, low-level design and testing strategy. Informs Q03-B (changes to default contributors) and Q04 (participant changes).

### D091 — Changes to default expense contributors (Q03-B)

**Approved · Option B · MVP.** When the organizer changes a game’s default contributors before settlement confirmation, automatically recalculate all existing expenses that use the default selection. Apply the new defaults to future expenses. Preserve explicit per-expense contributor overrides. Apply D090 to recalculated shares, audit the changes under D022 and invalidate affected settlement previews under D031.

**Rationale.** One correction to the default selection updates all linked expenses consistently without manual edits. Adding a fifth default contributor changes an earlier $40 default split from four $10 shares to five $8 shares. An explicitly overridden four-person split stays at $10 each.

**Traceability.** FIN-03, FIN-10 and FUN-04. Builds on D011, D019, D022, D031 and D090. Affects FR-06, FR-09 and FR-20. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q03-C (empty selections), Q04 (participant changes), Q10 (permissions) and Q16 (AI commands).

### D092 — Required expense contributors (Q03-C)

**Approved · Option A · MVP.** Every recorded expense must have at least one contributor. Reject any save or change that would leave an expense without contributors. Allow empty game defaults only when no expenses depend on them. Before clearing defaults, remove affected expenses or assign each an explicit, nonempty contributor selection.

**Rationale.** Keeping every expense allocated makes balances reproducible and avoids assigning a cost to the payer without permission.

**Traceability.** FIN-03, FIN-10 and FUN-04. Builds on D015, D019, D022, D090 and D091. Affects FR-05, FR-06 and FR-20. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q03-D (payer outside the split), Q04 (participant changes) and Q16 (AI commands).

### D093 — Mandatory payer participation (Q03-D)

**Approved · Option B · MVP.** Automatically include the recorded payer exactly once in the equal split for that expense, including when the payer is the host. Apply this rule to default and overridden splits and when recalculating them. D016 still permits excluding a host from expenses paid by others. D092 continues to govern empty defaults.

**Rationale.** A consistent payer inclusion rule simplifies entry and validation. If John pays $60 and three other players share the expense, each owes $15. John receives a $60 credit less his $15 share, for a net credit of $45.

**Traceability.** FIN-03 and FIN-10. Qualifies D015–D016 and builds on D017–D019, D021 and D090–D092. Affects FR-06, FR-20 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q04 (payer removal) and Q16 (AI expense commands).

### D094 — Expenses paid by a removed player (Q04-A)

**Approved · Option B · MVP.** Removing a player before settlement automatically reverses every expense they paid in that game, including the payer credit and all contributors’ shares. Preserve the audit history, recalculate affected balances and invalidate the settlement preview. Early departure under D012 does not trigger removal.

**Rationale.** This keeps removal consistent with D014 and avoids manual reassignment. It can also reverse legitimate shared expenses. For a $100 item split among five people including the payer, removing the payer cancels their $80 net credit and each other contributor’s $20 charge.

**Traceability.** FIN-03, FIN-05 and FUN-04. Builds on D014, D017, D022, D031, D092 and D093. Affects FR-06, FR-09, FR-19 and FR-20. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q04-B (expenses paid by others), Q10 (permissions) and Q16 (AI actions).

### D095 — Removing an expense contributor (Q04-B)

**Approved · Option A · MVP.** When a player is removed before settlement, automatically remove them from each expense split they joined where someone else paid. Preserve the expense amount and payer. Divide the full cost equally among the remaining contributors in that split, including the payer. Apply D090 to remainders. This applies to both default and individually overridden splits. Audit the changes and invalidate affected settlement previews. D094 governs expenses the removed player paid.

**Rationale.** Automatic redistribution preserves reimbursement and avoids manual corrections. A $100 expense shared by five becomes four $25 shares after one nonpaying contributor is removed.

**Traceability.** FIN-03, FIN-10 and FUN-04. Builds on D014, D019, D031 and D090–D094. Affects FR-06, FR-09, FR-19 and FR-20. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q04-C (temporary departures and rejoining), Q10 (permissions) and Q16 (AI actions).

### D096 — Expense participation during temporary absence (Q04-C)

**Approved · Option A · MVP.** Early departure and rejoining leave expense participation unchanged. Use the current game defaults and individual expense overrides even while a player is away. Rejoining does not undo explicit changes made during the absence. D094 and D095 apply only to removal.

**Rationale.** Returning chips does not end an agreement to share costs. An organizer can exclude an absent player from a specific expense without changing other allocations.

**Traceability.** FUN-04 and FIN-03. Builds on D012, D013, D019 and D091–D095. Affects FR-05, FR-19 and FR-20. Future alignment covers requirements, database, API, UI/UX and testing strategy. Related decisions include Q04-D (adjustments on rejoining), Q10 (permissions) and Q16 (AI commands).

### D097 — Return-specific adjustments on rejoining (Q04-D)

**Approved · Option A · MVP.** When a player rejoins, reverse the prior return and automatically reverse each adjustment linked to that return. Preserve the original entries and reversal history. Keep unrelated adjustments active. Restore only the physical points surrendered and require a fresh return. Invalidate the previous settlement preview under D031.

**Rationale.** This prevents double-counting without discarding independent corrections. A player who surrendered 350 points and received a return-specific +10 adjustment resumes with 350 points before any new purchases.

**Traceability.** FIN-05 and FUN-04. Builds on D013, D023–D025, D031 and D096. Affects FR-05, FR-06, FR-19 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q05 (adjustment scope and linkage), Q10 (permissions) and Q16 (AI actions).

### D098 — Full settlement reset on rejoining (Q04-E)

**Approved · Clarification option A · MVP.** When a player rejoins, restore all physical chips they returned, reverse the return and linked adjustments under D097, and allow additional buy-ins under the usual limits. Invalidate the preview and cancel every current automatic and custom transfer instruction in the game, including transfers between other players. Preserve audit history and previous finalized versions. Expense participation remains unchanged under D096.

**Rationale.** Resumed play can change everyone’s obligations. Start settlement from scratch at game end after fresh returns and reconciliation. Carry no prior instructions forward, even if still valid. Require organizer review and explicit confirmation under D030. This is a rejoining-specific exception to D031.

**Traceability.** FIN-06, FIN-07 and FIN-08. Builds on D013, D028–D031, D035 and D096–D097. Affects FR-07–FR-09 and FR-19. Future alignment covers requirements, database, API, UI/UX and testing strategy. Related decisions are Q04-F (removal), Q06 (settlement) and Q16 (AI actions).

### D099 — Full settlement reset on player removal (Q04-F)

**Approved · Option A · MVP.** Removing a player before settlement invalidates the preview and cancels every current automatic and custom transfer instruction in the game, including transfers between remaining players. Preserve audit history and prior finalized versions. After reversals, expense recalculation and reconciliation, generate a fresh settlement for organizer review and confirmation. Early departure alone does not trigger removal.

**Rationale.** Removal can change other players’ balances through expense reversals and redistribution. Applying the same reset as D098 avoids stale instructions, at the cost of re-entering any desired custom transfers.

**Traceability.** FIN-06, FIN-08 and FUN-04. Builds on D014, D094, D095 and D098. Overrides D031 for removal. Affects FR-07, FR-09 and FR-19. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D100 — Unlocking game settings after reversals (Q04-G)

**Approved · Option B · MVP.** Unlock the buy-in amount and points per buy-in only if the game has never been finalized, all purchases have been reversed and no active returns, expenses, adjustments or settlement instructions remain. Preserve earlier settings and reversed transactions in the audit history. Lock both settings again on the next recorded buy-in. Reopening a previously finalized game does not qualify.

**Rationale.** Organizers can correct setup mistakes without recreating the game or changing the meaning of earlier transactions. Reversals preserve financial history, so D038 still restricts permanent deletion.

**Traceability.** FIN-01, FUN-01 and FUN-06. Qualifies D010 and builds on D009, D038, D084 and D099. Affects FR-04, FR-05, FR-09 and FR-10. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q10 (permissions), Q11 (game lifecycle) and Q16 (AI actions).

### D101 — Automatic chip adjustment direction (Q05-A)

**Approved · Option A · MVP.** The server determines the sign from the remaining discrepancy: issued points minus returned points minus active signed adjustments. A shortage requires a positive adjustment, an excess a negative one. The organizer chooses the affected players, unsigned quantities and mandatory reason. Preserve original returns and audit adjustments separately. Block settlement until returned points plus active signed adjustments equal issued points. Encourage correcting identifiable entry errors first.

**Rationale.** Deriving the sign prevents accidental adjustments in the wrong direction. With 2,000 points issued and no prior adjustments, 1,990 returned requires +10 and 2,020 returned requires −20. At $10 per 200 points, the assigned balances change by +$0.50 and −$1.00 respectively.

**Traceability.** FIN-01 and FIN-05. Builds on D023–D025, D081, D082 and D097. Affects FR-05, FR-06 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q05-B (limits), Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D102 — Partial discrepancy allocation (Q05-B)

**Approved · Option A · MVP.** Organizers may allocate a discrepancy in stages across multiple players. Each allocation requires a reason and a positive whole-point quantity. At commit, the server derives the direction under D101 and rejects any quantity above the magnitude of the current remaining discrepancy. Block settlement until the discrepancy is zero.

**Rationale.** Organizers can resolve known portions as they investigate without overcorrecting. After allocating 60 of 100 missing points, 40 remain. Reject an allocation of 41. Allocating 25 and then 15 resolves the shortage.

**Traceability.** FIN-05 and SEC-02. Builds on D023–D025, D081 and D101. Affects FR-06, FR-09 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q05-C (per-player limits), Q06 (settlement) and Q16 (AI actions).

### D103 — Direction of automatic discrepancy allocation (Q05-C1)

**Approved · Owner clarification · MVP.** After initial manual review, if total gains exceed total losses, recover the difference by reducing winners’ gains. If total losses exceed total gains, distribute the difference by reducing losers’ losses. Keep adjustments separate from original poker results under D024 and D039.

**Rationale.** Reconcile the game without increasing losses or increasing winnings. For $110 of gains and $100 of losses, deduct $10 from winners. For $100 of gains and $110 of losses, credit $10 to losers.

**Traceability.** FIN-01 and FIN-05. Builds on D023–D025, D039 and D101–D102. Affects FR-05, FR-06 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing. Q05-C2 covers eligible players and weighting. D105 and D107–D110 cover rounding, limits and confirmation. Informs Q06, Q10 and Q16.

### D104 — Proportional discrepancy allocation (Q05-C2)

**Approved · Option A · MVP.** After initial manual review, allocate the remaining discrepancy across all winners when collecting or all losers when distributing (D103). Exclude break-even players. Weight each eligible player by the absolute size of their poker gain or loss divided by the total absolute result of the eligible side. Exclude expenses from the weights.

**Rationale.** The same percentage applies to each eligible result before whole-point rounding. For eligible gains of $60, $30 and $10, collect $10 by deducting $6, $3 and $1 respectively. For losses of the same magnitudes, distribute $10 as credits in those proportions.

**Traceability.** FIN-01 and FIN-05. Builds on D023–D025, D039 and D101–D103. Affects FR-05, FR-06 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing. D105 covers whole-point rounding. D106 defines eligibility and weights after manual adjustments. D110 requires separate confirmation. Informs Q06, Q10 and Q16.

### D105 — Whole-point rounding for proportional adjustments (Q05-C3)

**Approved · Option A · MVP.** Calculate exact nonnegative proportional shares of the remaining discrepancy magnitude under D104. Round each magnitude down to whole points. Assign one additional point per player in descending order of fractional remainder until the full magnitude is allocated. Break ties by original game joining order under D089. Only then apply the direction under D103.

**Rationale.** This keeps the total exact and minimizes distortion of proportional shares. Collecting 11 points at weights of 60%, 30% and 10% produces magnitudes of 6.6, 3.3 and 1.1, then signed adjustments of −7, −3 and −1 points.

**Traceability.** FIN-01, FIN-02 and FIN-05. Builds on D081, D088, D089 and D102–D104. Affects FR-05, FR-06 and FR-21. Future alignment covers requirements, low-level design, API and testing strategy. Informs Q05-C4 (prior manual adjustments), Q06 (settlement) and Q16 (AI actions).

### D106 — Automatic allocation after manual adjustments (Q05-C4)

**Approved · Option A · MVP.** Apply active manual adjustments to each player’s original poker result in points. Use these corrected balances for both eligibility and proportional weights when allocating the remaining discrepancy under D103–D105. A manually adjusted player remains eligible if still on the relevant side. Exclude corrected break-even players and expenses. Preserve manual entries separately and keep D039 poker statistics based on original results.

**Rationale.** Corrections affect the balance available for reconciliation. With original results of +600, +300, +100 and −900, a manual −40 on the first player leaves 60 excess points. Corrected gains of 560, 300 and 100 yield exact shares of 35, 18.75 and 6.25. Deducting 35, 19 and 6 leaves +525, +281, +94 and −900, totaling zero.

**Traceability.** FIN-01, FIN-05 and FIN-09. Builds on D023–D025, D039 and D101–D105. Affects FR-06, FR-11 and FR-21. Future alignment covers requirements, low-level design, API and testing strategy. Informs Q05-D (manual adjustment limits), Q06 (settlement) and Q16 (AI actions).

### D107 — Nonnegative returns and winner-only deductions (Q05-D)

**Approved · Option A with owner clarification · MVP.** Returned points plus cumulative active adjustments must remain nonnegative. Only players with a positive current poker gain before expenses may receive a negative discrepancy adjustment, whether manual or automatic. Recheck eligibility after each adjustment. Exclude losing and break-even players. Correct confirmed missed purchases through buy-in records.

**Rationale.** A positive chip return can still represent a poker loss. A player returning 40 of 400 purchased points is down 360 points and cannot receive a discrepancy deduction. D103–D106 still govern automatic credits to losing players.

**Traceability.** FIN-01 and FIN-05. Builds on D006, D023–D025 and D101–D106. Affects FR-05, FR-06 and FR-21. Future alignment covers requirements, database, API, UI/UX and testing. D108 caps deductions at break-even. Informs Q06, Q10 and Q16.

### D108 — Cap deductions at remaining poker gains (Q05-D1)

**Approved · Option A · MVP.** A discrepancy deduction may reduce a winner to break-even but may never turn that winner into a loser. At commit, limit the deduction in whole points to the smaller of the outstanding excess and the player’s current poker gain after active adjustments, excluding expenses. Allocate any remaining excess among other eligible winners.

**Rationale.** Reconciliation should not create a poker loss. If the game must collect $10 and John has $3 in remaining gains, at most $3 can come from John. The other $7 must come from other eligible winners.

**Traceability.** FIN-01 and FIN-05. Builds on D101–D107. Affects FR-06 and FR-21. Future alignment covers requirements, API, low-level design, UI/UX and testing. Related decisions include Q05-D2 (manual credits), Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D109 — Cap credits at remaining poker losses (Q05-D2)

**Approved · Option A · MVP.** Only players with a current poker loss may receive positive discrepancy adjustments. For manual and automatic credits, enforce a whole-point maximum equal to the smaller of the remaining game shortage and the player’s remaining loss after active adjustments, excluding expenses. Recheck at commit. A credit may bring a player to break-even but never into profit.

**Rationale.** This mirrors D108 and prevents reconciliation from creating winnings. If the game must distribute $10 and John is down $3, credit him at most $3. If he receives that amount, $7 remains for other eligible players.

**Traceability.** FIN-01 and FIN-05. Builds on D101–D108. Affects FR-06 and FR-21. Future alignment covers requirements, API, low-level design, UI/UX and testing. Informs Q05-E (confirmation), Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D110 — Separate confirmation of automatic adjustments (Q05-E)

**Approved · Option A · MVP.** After manual review and any corrections, the organizer selects Auto Adjust to preview each proposed adjustment and resulting balance. The preview alone records no adjustments. Record the reviewed adjustments with their reason and audit history only after explicit organizer confirmation. Require full reconciliation before settlement and separate review and confirmation of settlement instructions under D030.

**Rationale.** A separate preview lets the organizer catch allocation errors before they affect balances and keeps the adjustment decision distinct from final settlement.

**Traceability.** FIN-05, SEC-02 and SEC-05. Builds on D023–D025, D030 and D101–D109. Affects FR-06, FR-08, FR-09 and FR-21. Future alignment covers requirements, API, database, UI/UX and testing. Informs Q05-F (revision permissions), Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D111 — Adjustment reversal permissions (Q05-F)

**Approved · Option A · MVP.** Any organizer with explicit financial adjustment permission for the group may reverse a recorded adjustment, including one recorded by another organizer. Require a reason and preserve the original adjustment and full audit history. Recalculate the discrepancy and invalidate existing settlement previews. A finalized game must first be reopened under D036.

**Rationale.** An authorized organizer can correct errors even if the original organizer is unavailable. Explicit permission, a reason and attributable reversal history preserve accountability.

**Traceability.** FIN-05, SEC-01 and SEC-05. Builds on D023, D031, D036, D047, D074 and D110. Affects FR-03, FR-09, FR-10 and FR-21. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q06 (settlement), Q10 (permissions) and Q16 (AI actions).

### D112 — Hybrid settlement optimization (Q06-A)

**Approved · Option C · MVP.** Apply valid custom transfer instructions first. Count only participants with nonzero remaining balances. When none remain, generate no additional transfers. For up to 12 such participants, find the exact minimum number of additional transfers. For 13 or more, use deterministic greedy matching without a minimum-count guarantee. Both paths must reconcile every participant exactly and present the result for organizer review and confirmation.

**Rationale.** Optimize small games exactly while keeping computation predictable for larger groups. Benchmark the initial threshold of 12, including cases where custom transfers reduce the eligible count from 13 to 12.

**Traceability.** FIN-04, FIN-06 and FIN-08. Builds on D026–D031, D088, D098–D099 and D101–D111. Affects FR-06–FR-09. Future alignment covers requirements, low-level design, API and testing strategy. Informs Q06-B (ties), Q06-C (duplicate routes) and Q13 (performance targets).

### D113 — Settlement tie-breaking order (Q06-B)

**Approved · Option A · MVP.** After applying D145, for otherwise equivalent automatic settlement choices, prioritize earlier-joining payers and recipients using original game joining order. Apply this rule to ties in both D112 strategies. Preserve valid custom instructions and the primary optimization objective.

**Rationale.** An unchanged game should produce the same transfer list on recalculation. Reusing the order from D089 and D090 makes the result predictable and easy to explain.

**Traceability.** FIN-04 and FIN-06. Builds on D026, D027, D089, D090 and D112. Affects FR-06–FR-08. Future alignment covers requirements, low-level design, API and testing strategy. Informs Q06-C (duplicate routes) and Q06-D (conflicting custom instructions).

### D114 — Consolidated payment instructions (Q06-C)

**Approved · Option A · MVP.** Combine distinct valid transfers with the same settlement version, currency, payer and recipient into one payment instruction for preview, confirmation and sharing. Preserve every underlying allocation, amount and custom or automatic origin in the audit history. Prevent duplicate command effects before aggregation.

**Rationale.** A $20 custom allocation and a $30 automatic allocation from John to Mike produce one $50 instruction. This reduces the number of payments and keeps the calculation explainable.

**Traceability.** FIN-04, FIN-06 and SEC-03. Builds on D026–D032, D035, D112 and D113. Affects FR-07–FR-09 and FR-13. Future alignment covers requirements, database, API, UI/UX and testing strategy. Informs Q06-D (conflicts), Q07 (revised instructions) and Q09 (sharing).

### D115 — Conflicting custom settlement instructions (Q06-D)

**Approved · Option A · MVP.** After financial changes, revalidate custom transfers individually and together against each payer’s remaining debt and each recipient’s remaining credit. Flag conflicting instructions, explain the conflict and show any excess. Preserve unrelated valid instructions. Block settlement until the organizer edits or removes the conflicting instructions and validation passes. Do not silently resize or discard them. The full resets for rejoining and removal under D098 and D099 still apply.

**Rationale.** Preserve organizer intent when several corrections are possible. If $60 and $40 instructions exceed a revised $80 obligation, show both and the $20 excess so the organizer can choose how to resolve it.

**Traceability.** FIN-04, FIN-06 and FIN-08. Builds on D026–D031, D098–D099 and D112–D114. Affects FR-07–FR-09. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q07 (revised instructions), Q10 (permissions) and Q16 (AI actions).

### D116 — Revised settlement instructions and payment warning (Q07-A)

**Approved · Option A · MVP.** After reconfirmation, show the new settlement version, revision date and time, superseded version reference and complete revised instructions within the recipient’s authorized view. Include a prominent warning in the app and manually shared summaries. Do not infer payment status or calculate outstanding amounts from prior instructions.

**Example wording.** “Version 2 replaces Version 1. If you have already made or received payments, reconcile them with the organizer before making additional payments.”

**Rationale.** External payments are untracked. A warning reduces the risk of duplicate payments while keeping reconciliation manual and payment tracking deferred.

**Traceability.** FIN-07, FUN-01 and SEC-05. Builds on D035–D037, D072, D114 and D115. Affects FR-08, FR-10 and FR-13. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q08 (statistics), Q09 (sharing) and Q15 (automated delivery).

### D117 — Statistics for reopened games (Q08-A)

**Approved · Option A · MVP.** Exclude reopened games from all statistics until settlement is confirmed again. Indicate when games are temporarily excluded for correction. Upon reconfirmation, count the game exactly once using its corrected poker result. Keep prior versions in history.

**Rationale.** This avoids reporting disputed or provisional results and prevents double counting. If games with results of +$100, −$40 and +$60 are finalized and the third is reopened, report two games and +$60 until reconfirmation.

**Traceability.** FIN-09 and FUN-07. Builds on D036–D041 and D116. Affects FR-10–FR-12. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q08-B (archival), Q08-C (ties) and Q09 (visibility).

### D118 — Statistics for archived games (Q08-B)

**Approved · Option C · MVP.** Include archived and unarchived finalized games by default. Offer three archive filters: all finalized games, unarchived finalized games only, and archived finalized games only. Exclude reopened and other unfinalized games in every view under D117.

**Rationale.** Archiving a finalized game preserves lifetime results while users can isolate archived or unarchived games for comparison. A +$100 archived result and unarchived results of −$40 and +$60 yield +$120 by default, +$20 unarchived and +$100 archived.

**Traceability.** FIN-09 and FUN-07. Builds on D038–D041 and D117. Affects FR-10 and FR-11. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q08-C (ties), Q09 (visibility) and Q11 (archive lifecycle).

### D119 — Break-even games and winning percentage (Q08-C)

**Approved · Option A · MVP.** Calculate winning percentage as wins divided by all eligible games played in the selected view, multiplied by 100. Count break-even games in the denominator and display them separately from wins and losses. Classify each game using poker profit or loss only, excluding expenses and adjustments.

**Rationale.** This measures how often the player finished with a profit. Six wins, three losses and one break-even game give six wins in ten games, or 60%.

**Traceability.** FIN-09 and FUN-07. Builds on D039–D041, D117 and D118. Affects FR-11. Future alignment covers requirements, API, UI/UX and testing. Informs Q08-D (break-even games in streaks) and Q08-E (game ordering).

### D120 — Break-even games reset streaks (Q08-D)

**Approved · Option A · MVP.** A break-even poker result ends both winning and losing streaks. Show the current streak and the longest winning and losing streaks. If the latest eligible game is break-even, there is no active streak. Use poker-only results under D039.

**Rationale.** Streaks measure consecutive outcomes. Two wins, a break-even game, three wins and a loss produce a longest winning streak of three and a current losing streak of one.

**Traceability.** FIN-09 and FUN-07. Builds on D039–D041 and D117–D119. Affects FR-11. Future alignment covers requirements, API, UI/UX and testing. Related decisions include Q08-E (game ordering) and Q08-F (reporting).

### D121 — Overall poker ROI only (Q08-F)

**Approved · Option A · MVP.** Display overall return on investment (ROI) only. For eligible games in the selected view and currency, divide total poker profit or loss by total valid buy-in value and multiply by 100. Exclude reversed purchases, expenses and adjustments. Do not average individual game ROI percentages.

**Rationale.** Overall ROI weights each game by the amount invested. A total poker profit of $60 on $350 of buy-ins yields 17.14% ROI.

**Traceability.** FIN-09 and FR-11. Builds on D009, D039–D041 and D117–D120. Future alignment covers requirements, API, UI/UX and testing. Q08-G addresses how to present results across currencies.

### D122 — Multi-currency statistics (Q08-G)

**Approved · Option B · MVP.** Combine nonfinancial statistics across eligible games in the authorized reporting scope, including games played, wins, losses, break-even counts and winning percentage. Group financial results by each game’s original currency. Calculate buy-ins, returns, poker profit or loss and overall ROI separately per currency. Do not convert, sum or average financial results across currencies.

**Rationale.** A player can see all 30 games across 20 USD games and 10 INR games while retaining distinct results. A $200 profit on $1,000 yields 20% USD ROI and a ₹5,000 profit on ₹50,000 yields 10% INR ROI.

**Traceability.** FIN-09 and FR-11. Builds on D039–D041, D077, D086, D087 and D121. Future alignment covers requirements, API, UI/UX and testing. Q09 and Q10 govern visibility and access.

### D123 — Group settlement sharing permissions (Q09-A)

**Approved · Option C · MVP.** The group owner configures settlement sharing independently of game activity and statistics visibility. By default, players can view their own instructions and organizers can share individual instructions subject to consent. Group settlement viewing and complete group sharing are disabled by default. When enabled, organizers may generate group summaries for authorized recipients subject to applicable player consent. Exclude contact details. Enabling settlement sharing grants no additional access to game activity or historical statistics.

**Rationale.** Private defaults preserve player control while allowing groups to share instructions when permitted. The app cannot guarantee delivery or control forwarding after manual sharing.

**Traceability.** SEC-07, FR-03 and FR-13. Builds on D032–D034, D045, D050 and D072. Future alignment covers requirements, security, API, UI/UX and testing. Informs Q09-B (missing consent), Q10 (permissions) and Q15 (automated delivery).

### D124 — Private instructions when group consent is missing (Q09-B)

**Approved · Option C · MVP.** If any affected player has not consented to group disclosure, limit permitted group communication to a general settlement announcement and secure application link. Omit player names, amounts and transfer details. The link grants no access by itself. Registered players sign in to view their authorized individual instructions. Provide accountless players with private instructions through an approved manual channel subject to consent. Apply D116 to revised instructions.

**Rationale.** The group can learn that settlement is ready without exposing any participant’s obligations or identifying who opted out.

**Traceability.** SEC-07 and FR-13. Builds on D032–D034, D042, D050, D072, D116 and D123. Future alignment covers requirements, security, API, UI/UX and testing. Informs Q09-C (unreachable players), Q10 (access) and Q15 (automated messaging).

### D125 — Unreachable players and settlement completion (Q09-C)

**Approved · Option B · MVP.** Allow finalization even if a player has no account or approved communication channel. Warn the organizer, identify players requiring manual follow-up and offer individual instructions to view or copy for private communication in person or through a consented channel. Generating or copying instructions does not establish delivery.

**Rationale.** This keeps games playable without mandatory contact collection while making missed notifications visible to the organizer.

**Traceability.** SEC-07, FR-08 and FR-13. Builds on D035, D042, D072, D116, D123 and D124. Future alignment covers requirements, security, API, UI/UX and testing. Informs Q09 manual delivery evidence, Q10 permissions and Q15 automated messaging.

### D126 — Default group permissions (Q10-A)

**Approved · Option B · MVP.** Apply these defaults when appointing organizers. Group owners can customize organizer permissions. Existing group isolation, visibility, consent, financial validation and audit rules continue to apply. Adding a participant to a game is separate from managing group membership.

| Permission | Owner | Organizer | Player |
|---|---|---|---|
| Create games | Yes | Yes | No |
| Add players to games | Yes | Yes | No |
| Record buy-ins and returns | Yes | Yes | Configurable under D048 |
| Manage expenses | Yes | Yes | No |
| Make financial adjustments | Yes | Yes | No |
| Reverse transactions | Yes | Yes | No |
| Generate settlements | Yes | Yes | No |
| Finalize settlements | Yes | Yes | No |
| Share settlement instructions | Yes | Yes | No |
| Reopen settled games | Yes | No | No |
| Archive or delete eligible games | Yes | No | No |
| Manage group members | Yes | No | No |
| Manage organizer permissions | Yes | No | No |
| Change group settings | Yes | No | No |
| Transfer ownership | Yes | No | No |

**Rationale.** Trusted organizers can run a poker night independently while owners retain control of historical records and group administration by default.

**Traceability.** SEC-01 and FR-03. Builds on D045–D050, D074, D076, D111 and D123. Future alignment covers requirements, security, API, database, UI/UX and authorization tests. Informs Q10-B (owner succession), Q11 (game lifecycle), Q14 (offline permissions) and Q16 (AI actions).

### D127 — Group ownership recovery (Q10-B)

**Approved · Option D · MVP and later.** Support standard account recovery and voluntary ownership transfer to a registered member with explicit recipient acceptance and audit history under D076. If the owner becomes unavailable, organizers retain their existing permissions. Inactivity alone never transfers ownership. Defer emergency succession to a future release.

**Rationale.** This keeps recovery simple for private groups and avoids an additional ownership takeover path. If the owner cannot recover access or initiate a transfer, owner-only operations may remain unavailable in the MVP.

**Traceability.** SEC-01 and FR-03. Builds on D043, D047, D065, D076 and D126. Future alignment covers requirements, security, API, UI/UX and testing. Related decisions include Q10 identity provider and recovery details, Q10-C (profile disputes) and Q18 (public availability).

### D128 — Disputed player profile claims (Q10-C)

**Approved · Option C · MVP.** Notify the group owner when another account claims an already linked profile. Never reassign automatically. Require the owner to verify the claimant’s identity, explicitly approve reassignment and record a reason. On reassignment, revoke the previous account’s access through that profile, preserve historical games and financial records, retain a complete audit trail and notify affected account holders.

**Rationale.** Owner review allows mistaken links to be corrected while protecting private game history. Under D127, a dispute may remain pending if the owner is unavailable.

**Traceability.** SEC-01, SEC-07 and FR-03. Builds on D042, D044, D046, D050 and D126. Future alignment covers requirements, security, database, API, UI/UX and testing. Related decisions include Q10 invitation access and identity verification, and Q12 privacy and audit retention.

### D129 — Group invitation approval defaults (Q10-D)

**Approved · Option B · MVP.** Group owners can configure membership approval. By default, accepting an email invitation grants membership automatically when the signed-in user verifies the addressed email. Shareable links and QR codes require approval by an authorized membership manager. Membership alone never links an existing player profile or grants access to its history.

**Later channels.** Default to verified recipient acceptance for individual SMS invitations and approval for WhatsApp group invitations. D075 still defers these integrations.

**Rationale.** Review requests from invitations that can be forwarded while keeping verified personal invitations convenient.

**Traceability.** SEC-01 and FR-22. Builds on D044, D049, D050, D075, D126 and D128. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q10 identity verification and expiry rules, Q12 invitation metadata retention and Q15 messaging.

### D130 — Optional game host (Q11-A)

**Approved · Option B · MVP.** Default the host to the organizer creating the game if they are a participant. Otherwise leave the host unset. Allow selection of another participating player or removal of the host designation. A game may start without a host. Hosting grants no administrative permissions or automatic expense reimbursement. Support historical filtering by host.

**Rationale.** This simplifies setup when the organizer hosts and plays while preserving flexibility when those roles differ.

**Traceability.** FUN-06, FR-04 and FR-11. Builds on D016, D017, D040, D093 and D126. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q11 game creation and group defaults. Q10 permissions remain independent of hosting.

### D131 — Progressive participation and settlement minimum (Q11-B)

**Approved · Option C · MVP.** Allow game creation and configuration with no participants. Record buy-ins and returns from the first participant onward. Require at least two game participants to generate or confirm a settlement, in addition to the existing reconciliation and confirmation rules. The first recorded buy-in locks the buy-in settings under D010, subject to D100.

**Rationale.** Organizers can set up before players arrive and record each purchase immediately while preventing a single-player settlement.

**Traceability.** FUN-01, FUN-04 and FR-04, FR-05, FR-07 and FR-08. Builds on D007, D010, D011, D025, D100 and D130. Future alignment covers requirements, API, UI/UX and testing. Related decisions include Q11 group defaults and Q14 offline entry.

### D132 — Archiving and restoring games (Q11-C)

**Approved · Option B · MVP.** Owners can archive and restore games by default and may delegate these permissions to organizers. Archived games are read-only until restored. Restore the previous lifecycle and financial state, including active, settled or reopened status. Restoring a settled game does not reopen it. Preserve transactions, settlement versions and audit history. Record the actor and time of each archive and restore operation.

**Rationale.** Reversible archival lets organizers correct an accidental archive without changing financial outcomes, bypassing reopening controls or losing history. D117 and D118 continue to govern reporting.

**Traceability.** FUN-01, FUN-02 and FR-10. Builds on D036, D038, D117, D118 and D126. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q12 (retention and audit) and Q14 (offline access).

### D133 — Leaving a poker group (Q12-A)

**Approved · Option B · MVP.** Deactivate membership in the group, immediately revoke access to its games, statistics and real-time subscriptions, and stop group notifications. Exclude the former member from active membership and future participant selections. Preserve historical game records, financial transactions, settlements and statistics. Keep the account and other group memberships intact. Allow rejoining through an authorized invitation.

**Rationale.** Ending group access preserves shared history without changing other groups. Departure alone does not remove a participant from an active game, reverse transactions or initiate personal data deletion.

**Traceability.** SEC-01, SEC-07 and FR-03. Builds on D042, D046, D050, D051, D126 and D128. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q12-B (account deletion), Q14 (offline revocation) and Q15 (notifications).

### D134 — Permanent account deletion (Q12-B)

**Approved · Option B · MVP.** Delete the application account, login associations, contact details (email, phone and WhatsApp), notification preferences and active memberships across groups. Replace the person’s historical identifiers with neutral labels specific to each group. Preserve shared game records, buy-ins, returns, expenses and settlements. Minimize retained financial audit records under the retention policy. Review remaining identifying information because labels alone cannot guarantee anonymity. When training features launch, delete retained training images through the D062 consent-revocation workflow.

**Rationale.** Remove personal account information while preserving the integrity of other players’ financial history and statistics.

**Traceability.** SEC-05, SEC-07, FR-01 and FR-03. Builds on D038, D046, D062, D127 and D133. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q12-C (owned groups), Q12 retention and Q17 (training data deletion).

### D135 — Account deletion by a group owner (Q12-C)

**Approved · Option B · MVP.** Show all owned groups before deletion and offer transfer to eligible registered members under D076. Transfer ownership only upon explicit acceptance. After the owner explicitly confirms deletion, archive each group without an accepted successor and complete account deletion under D134. These ownerless groups remain read-only. Preserve historical records and existing authorized read access for remaining members without expanding visibility or automatically assigning a new owner.

**Rationale.** Groups with accepted successors can continue operating. A lack of volunteers does not block account deletion or erase shared history. This is an exception to D047’s single-owner rule for archived groups only.

**Traceability.** SEC-01, SEC-07 and FR-03. Builds on D047, D076, D127 and D132–D134. Future alignment covers requirements, security, database, API, UI/UX and testing. Informs Q12 retention and Q18 future recovery of ownerless groups.

### D136 — Unfinished games during ownerless group archival (Q12-D)

**Approved · Option B · MVP.** When account deletion would archive a group without an accepted successor, identify active and reopened games. Warn the owner that archival prevents further entries, corrections and settlement confirmation. Recommend completing the games or transferring ownership. Allow the owner to proceed after explicitly confirming the consequences.

Archive unfinished games as unresolved and read-only. Preserve all financial records and prior settlement versions under D134–D135. Exclude unresolved games from finalized statistics. Do not automatically calculate settlements or reverse transactions.

**Rationale.** The owner can complete account deletion while preserving recorded activity without treating unfinished games as settled.

**Traceability.** FIN-07 and FUN-01. Builds on D035, D038, D117, D132, D134 and D135. Affects FR-03, FR-10 and FR-11. Future alignment covers requirements, database, API, UI/UX and testing. Informs Q12 export and retention and Q18 future recovery of ownerless groups.

### D137 — Personal CSV exports (Q12-E)

**Approved · Option B · MVP.** Provide Download My Data in CSV format with date-range filtering and currency identification. Include game participation, buy-ins, returns, expenses, adjustments, settlement instructions, poker profit or loss and statistics. Restrict each export to the requesting user’s currently authorized personal records. Exclude group-wide exports and defer Excel and PDF reports.

**Rationale.** Players can analyze their own history in spreadsheet tools while keeping the MVP simple and avoiding group-wide disclosure.

**Traceability.** SEC-07 and FR-11. Builds on D039–D041, D050, D121–D122 and D133–D134. Future alignment covers requirements, security, API, UI/UX and testing, including authorization, sensitive-field filtering and spreadsheet formula injection protection. Informs Q12-F (accountless requests) and Q12 retention.

### D138 — Privacy requests from unregistered players (Q12-F)

**Approved · Option B · MVP.** A player without an account may request access, correction or deletion through the group owner without registering. After verifying identity, the owner may provide only that player’s authorized individual records, correct inaccurate profile details or remove personal information under D134 while preserving de-identified shared financial history. Audit the request and action. This workflow does not authorize group-wide exports.

**Rationale.** Private groups can handle verified requests through existing profile and export workflows without a separate self-service portal.

**Traceability.** SEC-07 and FR-01. Builds on D042, D044, D128, D134 and D137. Future alignment covers requirements, security, API, UI/UX and testing. Q12-G covers requests when no owner is available under D127 or D135. Q12 retention and audit rules remain open.

### D139 — Restricted platform administrator access (Q12-G)

**Approved · Option B · MVP.** Routine platform access covers application health, performance, infrastructure, costs and aggregate usage. Private group data, including contacts, transactions and settlements, requires exceptional access for support or verified privacy requests, including when the group owner is unavailable or the group is ownerless. Require a documented reason, limited scope, a time limit and an audit trail. Support access cannot modify financial results or confer group ownership.

**Rationale.** This provides a fallback for D138 while keeping routine administration separate from private group activity and preserving the financial history of archived groups.

**Traceability.** SEC-01, SEC-05, SEC-07 and NFR-01. Builds on D126–D128 and D134–D138. Future alignment covers security, requirements, API, operations and testing. Informs Q12 audit retention and Q13 operational access controls.

### D140 — Single US Azure region for MVP (Q12-H and Q13-A)

**Approved · Option A · MVP.** Host the application and PostgreSQL database together in one US Azure region. Evaluate East US and East US 2 during technical review. The exact region, service tiers and spending limits remain open. Verify backup, monitoring and identity processing locations separately, and assess AI and speech processing locations before those milestones.

**Rationale.** One primary region simplifies operations and avoids duplicate regional infrastructure for initial personal use. This choice does not establish end-to-end US residency for every provider.

**Traceability.** OPS-01, OPS-05 and NFR-04. Builds on D065, D067, D068 and D139. Future alignment covers Azure deployment, security, architecture and operational testing. Informs Q12 retention, Q13 recovery and cost targets, and TECH-09 hosting and networking.

### D141 — Category-based retention (Q12-I)

**Approved · Option B · MVP and later features.** Keep game and settlement history while the group remains active, with periodic review. Keep financial transactions and financial audit history for the same period as the associated game. Review ownerless archived groups for deletion after three years. Deletion requires review.

Keep expired invitations for 30 days after expiry, application diagnostic logs for 30 days, security audit logs for 90 days and database backups for 14 days.

**Later features.** By default the application retains no AI prompts or voice recordings. Process camera images transiently unless training consent is granted. Keep consented training images until consent withdrawal or the approved retention deadline, whichever comes first.

**Rationale.** Preserve the records needed to reconstruct settlements while limiting storage and exposure of personal and operational data.

**Traceability.** SEC-05, SEC-07 and NFR-03. Builds on D038, D062, D118 and D134–D140. Future alignment affects privacy and security requirements, data model, Azure deployment, AI and camera architecture and recovery tests. TECH-09 and TECH-12 must verify provider retention, cleanup and restore behavior. Retention for inactive groups with owners and the training deadline remain open. Review applicable privacy and audit obligations before public availability.

### D142 — Technical architecture package

**Approved · Option A · TECH-01 through TECH-12 and Q08–Q13 defaults.** One approval covers the package. Existing financial rules remain binding. No provisioning, paid spend or baseline edits authorized.

| ID | Approved approach and rationale | Findings and dependencies |
|---|---|---|
| TECH-01 | Modular monolith with simplified Clean Architecture. Keep module boundaries clear within one deployment to reduce operational complexity. | ARC-01–02 |
| TECH-02 | .NET 10, ASP.NET Core, EF Core and PostgreSQL for relational consistency and transactional writes. | TECH-01, ARC-03 |
| TECH-03 | Decimal money, transactional ledger, auditable reversals and settlement balance checks. AI cannot independently calculate or approve settlements. | TECH-02, FIN-01–10, SEC-04 |
| TECH-04 | Check game versions atomically and use idempotency keys to prevent conflicting and duplicate writes. | TECH-03, SEC-02–03 |
| TECH-05 | REST, OpenAPI and generated TypeScript contracts to keep clients aligned with server APIs. Enforce authorization on the server. | TECH-04, ARC-05, SEC-01 |
| TECH-06 | React SPA, TypeScript, Vite, Material UI and TanStack Query for responsive UI and server state. | TECH-05, OPS-03 |
| TECH-07 | Application-hosted SignalR with reliable event publishing and access revocation. Revisit scale-out when needed to avoid early managed service costs. | TECH-04–05, SEC-06 |
| TECH-08 | xUnit, PostgreSQL integration tests, Vitest and Playwright. Automate reconciliation tests for rounding, adjustments and settlements. | TECH-03–07, OPS-06 |
| TECH-09 | First cloud deployment targets Azure Static Web Apps, Container Apps, smallest suitable burstable PostgreSQL Flexible Server tier, managed identities and Key Vault where needed. Validate Entra External ID against email codes, Google and Microsoft before provider commitment. | D043, D073, D140–141, SEC-01, OPS-01 |
| TECH-10 | Docker Compose for repeatable local development before cloud spending. | TECH-02, D067 |
| TECH-11 | Terraform and GitHub Actions with OIDC at cloud milestones for reproducible deployments without long-lived deployment credentials. Owner controls production releases. | TECH-08–10, D068, OPS-04 |
| TECH-12 | Azure Monitor, Application Insights with controlled ingestion, recovery tests and retention cleanup. Reapply deletion requirements after restoration. | TECH-09, D141, SEC-05, SEC-07, OPS-01, OPS-05 |

**Approved functional defaults**

- Q08-E · Order by original game start time, breaking ties by stable game ID. Reconfirmation cannot reorder games or change streak chronology. Use Monday through Sunday in group time, preserving historical boundaries after zone changes. D078, D117–D120, FR-11, FIN-09, FUN-07.
- Q09 · Record generation and manual sharing actions only as evidence of those actions. Never infer delivery or payment completion. D035, D123–D125.
- Q10 · Invitations expire after seven days and pending membership requests after 14 days. Require verified account access for recovery and ownership-sensitive actions. D126–D129, D141.
- Q11 · Configurable defaults are USD, $10 for 200 points, one initial buy-in, whole and half increments and no cap. Include secure profile linking and accepted, audited ownership transfer in MVP. D044, D076, D080, D083, D127–D130.
- Q12 · Apply D141 through TECH-09 and TECH-12. Provider retention and unresolved privacy policies remain separate.
- Q13 · Target 30 players per game and 10 concurrent active games. P95 standard reads under 300 ms and writes under 500 ms. Settlement under one second and real-time updates under two seconds. Target 99.5% monthly availability, 15-minute RPO and four-hour RTO. Validate by load and recovery tests. Support the latest two major versions of Chrome, Edge, Safari and Firefox.
- Q13 · Prefer East US 2 pending comparison with East US under D140. Measure usage before setting a monthly budget. Alert at 50%, 80% and 100%. Obtain separate approval before paid provisioning.

**Future alignment.** Update requirements, high-level and low-level design, database, API, UI/UX, security, testing and Azure deployment documents only when authorized. The learning roadmap starts with local React and .NET, then Azure. React Native, generative AI, agents, speech, Python computer vision and MLOps remain later learning milestones. AI and ML designs depend on Q16–Q17. Q14–Q18 remain open.

### D143 — Original and corrected poker history (Q08-H)

**Approved · Option C · MVP.** Show original poker profit or loss, signed discrepancy adjustments and corrected poker profit or loss together. Corrected equals original plus active adjustments. Exclude expenses from both results. Count each eligible game once. D144 supersedes the original-only basis for statistics. No change to settlement.

**Rationale.** Game 01 shows why reported winnings can exceed losses before reconciliation. Displaying both amounts explains the difference without losing the original result.

**Traceability.** FR-11, FR-25, FIN-09 and FUN-07. Extends D039–D041 and D106. Depends on D117–D122, D137 and D142. No new pending dependency. See requirements, low-level design, database, API, UI/UX, testing strategy and [Game 01](game-01.md).

### D144 — Selectable statistics basis (Q08-I)

**Approved · Option C · MVP.** Default to corrected poker results. Allow switching to original results for the same eligible games. Corrected includes active signed discrepancy adjustments. Both exclude expenses. Apply the selection to overall ROI by currency, average result, biggest win and loss, charts, wins, losses, break-even counts, win percentage and streaks. Preserve D143 side-by-side history, purchase totals and settlement instructions.

**Rationale.** Reconciled results are visible first. Original results let players see how adjustments affected their record.

**Traceability.** FR-11, FIN-09 and FUN-07. Supersedes the original-only statistics rule in D143 and qualifies D039, D106 and D119–D121. Retains D117–D118, D122 and D142 eligibility, currency and ordering rules. No pending dependency. See requirements, low-level design, API, UI/UX, T16 and [Game 01](game-01.md).

### D145 — Consolidated instruction tie-break (Q06-E)

**Approved · Option A · MVP.** Preserve valid custom allocations. Keep D112 as the primary optimization rule. When additional allocation counts tie, prefer fewer distinct instructions after D114 consolidation. Use D113 original joining order for remaining ties. For 13 or more nonzero residuals, apply the preference to equivalent greedy choices without a global minimum guarantee.

**Rationale.** [Game 05](games-02-05.md) needs two additional allocations either way. Combining the $5 custom and $10 automatic allocations into one $15 instruction eliminates one payment while retaining both audit records.

**Traceability.** FIN-04, FIN-06, FR-07–FR-09 and FR-13. Qualifies D113 under D027 and D112–D115. Requirements, low-level design, Game 05 and T15 reflect the change. No pending dependency.

### D146 — Personal Microsoft accounts for MVP sign-in

**Approved · MVP.** Microsoft sign-in under D043 and D073 targets personal
Microsoft accounts. Work/school Microsoft account federation is deferred and
is not required for MVP or AUTH-01 acceptance. Email one-time codes, Google,
and secure linking and recovery remain required.

**Rationale.** Personal accounts better fit sign-in for a friends-and-family
gaming application without depending on an employer or school for access.

**Traceability.** Qualifies D043 and D073; affects FR-03, AUTH-01 and
AC/TC-AUTH-01. D147 subsequently specifies linking and recovery policy;
provider compatibility remains open under Q10. This decision does not select a final identity provider or authorize
changes to existing tenant resources.

### D147 — Sign-in linking and account recovery (Q10)

**Approved · MVP · 2026-12-18.** Linking a sign-in method requires recent
authentication to the existing account and independent proof of control of
the new method. Never merge accounts solely because email addresses match.
Reject a method already attached to another account, and concurrent or
replayed attempts; conflicts require review, not automatic merging. Unlinking
requires recent authentication and another verified, usable sign-in method.
Audit and notify without exposing secrets.

Recover access through an existing linked method, or by recovering the email
mailbox or the upstream Google or Microsoft account. There is no manual
platform override when all methods are unavailable; access may be permanently
lost. D128 profile-claim review remains separate from account recovery.
D127 continues to prohibit ownership transfer through inactivity or emergency
succession in MVP.

After verified compromise or recovery, revoke application sessions and pending
link/recovery requests, notify previously verified channels where safe, audit
the action, rate-limit attempts, and require fresh sign-in. Prevent linking and
unlinking for 24 hours after recovery. Do not promise that Poker AI can revoke
upstream provider sessions.

**Rationale.** Proof of control and collision rejection reduce account takeover
and accidental merging. The no-override rule avoids an unverified support
takeover path but can permanently lock out a user who loses every method.

**Traceability and limits.** FR-03, NFR-01, AUTH-01, AUTH-03 and AUTH-04;
AC/TC-AUTH-01/03/04. Provider capability, including recovery-event detection,
session revocation, linking and notifications, remains unverified. Technical
thresholds and implementation design require validation; this decision does
not implement controls, select a provider or authorize tenant changes.

### D148 — Owner-approved profile claims and read-only game access

**Approved direction, pending implementation.** Profiles may have an email address,
a mobile number, both or neither. A signed-in user can request a profile claim
after verifying control of either matching contact. One verified match is
sufficient. If both match the same profile, create only one request for that
account and profile. Resolve conflicting matches within a group manually before
linking. Each group requires separate approval.

Keep both contacts private from other players. A mobile verification code
proves control for the claim only. Mobile sign-in remains deferred, as do SMS
invitations under D075. Live SMS verification requires separate provider and
cost approval. A changed or reassigned number never transfers profile access.

Only that group's owner can approve or decline the request. Approval links the
existing profile and its history and grants Player access in that group. Contact
matching alone grants no access. Never merge accounts or replace an existing
link automatically. Route contested links to D128. Group approval cannot recover
a sign-in account or bypass D147.

Players can read the entire game they participate in, including everyone's
buy-ins, returns, expenses, splits, reversals, adjustments, results and settlement
instructions. Players cannot submit or change game data, approve, finalize or
share settlements. This supersedes own-activity limits within that game and
D048/D126 Player self-entry options. Private contact details, other games,
group administration, exports and cross-game statistics gain no new access.
Owner and Organizer game permissions otherwise remain unchanged.

**Rationale.** A single request and owner decision make onboarding simpler.
Everyone at the table can check the same figures without changing the ledger.

**Traceability.** FR-01, FR-03, FR-22 and AUTH-06. Review D126–D129 and D147
before resuming AUTH-04. Provider proof and migration remain unverified.
