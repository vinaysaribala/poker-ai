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
- **D010** Lock amount and points per buy-in after the first recorded buy-in.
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
- **D031** Invalidate the preview after financial changes. Recalculate while preserving valid custom transfers.
- **D032** Offer individual instructions or a group summary through WhatsApp groups and registered email, SMS or WhatsApp destinations, staged by D072.
- **D033** Support configurable automatic and manual sending, staged by D072.
- **D034** Respect player channel preferences and consent when organizers choose channels.

## History and statistics

- **D035** Defer payment completion, partial payments and outstanding payment tracking. Confirmation finalizes game instructions.
- **D036** Allow organizer reopening with a mandatory reason. Preserve previous versions and audit history and generate revised instructions.
- **D037** Notify all players when re-finalized, marking the previous version superseded. Respect consent and D072.
- **D038** Permanently delete only games without financial transactions. Archive others.
- **D039** Player profit and loss includes poker only, excluding expenses and adjustments.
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
