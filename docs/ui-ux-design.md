# UI/UX design

## Experience goals

- Make a poker-night organizer's core task fast: create a game, record activity, understand each balance, and confirm settlements.
- Always show units and explain whether a value is chips, buy-in units, or currency.
- Keep financial calculations consistent across web/mobile by rendering server results.
- Make AI and computer vision optional accelerators, never hidden sources of truth.
- Support accessible, legible use around a table and on small screens.

## Proposed information architecture

```text
Home / active games
  Games
    Game overview
      Participants and activity
      Balance summary
      Settlement proposal / history
      Activity audit
  Profiles
  Statistics
  Assistant (text / voice)
  Settings
    Account and sharing
    Privacy / consent
```

## Core journeys

1. **Create game:** set date and approved game rules; allow an empty roster and optional participating host; review expense arrangement before opening the game.
2. **Record activity:** select participant, action, quantity, and unit; show updated canonical balance and confirmation feedback.
3. **Review and settle:** inspect all balances and transfer proposal, understand source values, edit only through allowed domain actions, confirm, then see versioned instructions and history.
4. **Use assistant (later):** speak/type a request, review interpreted game/person/value, clarify ambiguity, preview any write, confirm or cancel.
5. **Use chip camera (later):** explain camera permission and transient processing, show detected denomination candidates and confidence, allow corrections, then submit only after user confirmation.
6. **View statistics:** show filters, included games, calculation definition, and settled/corrected status.

## Decision points in the web MVP

Use React, TypeScript, Vite and Material UI with TanStack Query (TECH-06). Refresh authorized data on version gaps.

- **Setup and entry.** Explain currency changes affect future games only. Show remaining cap, locked settings and approximate return equivalents. Require a second participant before settlement. Warn that rejoin or removal clears every draft instruction. Preview reversed expenses and redistributed shares on removal.
- **Review.** Keep the payer selected. Distinguish inherited splits and overrides. Show the outstanding point difference and each eligible player's limit. Auto Adjust opens a before-and-after preview with reason and its own confirmation. Show custom conflicts with excess amounts. Disable settlement confirmation until reconciled.
- **History.** Show archived games read-only with authorized restore. Mark reopened games excluded from reports. Offer all, archived and unarchived finalized views with currency-specific ROI. Show revision timestamp, prior version and a warning to check previous payments. Provide private copy and follow-up warnings under D123–D125.
- **Account.** Separate membership from profile claims. Offer group leave, Download My Data and permanent deletion as distinct actions. List groups, successor acceptance and unfinished games before final deletion confirmation (D133–D138).

## Responsive behavior

- **Web wide:** persistent navigation, game summary and participant ledger side by side where space permits.
- **Web narrow/native:** prioritize current game and a clear participant list; use focused detail screens or sheets instead of dense tables.
- Keep primary actions reachable; avoid destructive actions near frequent record-entry controls.
- State connectivity and data freshness for realtime sessions; provide an explicit resync affordance.

## Financial UX and safety

- Label each amount with its unit and currency. Do not render ambiguous bare numbers.
- Distinguish current balance, proposed transfer, confirmed transfer, and historical adjustment.
- Before confirmation, summarize payer, payee, amount, currency, source state, and whether the operation is reversible.
- Never rely on color alone; use text/icon/accessible labels for positive, negative, and zero states.
- Confirm destructive actions and explain history effects. Do not silently overwrite settled state.
- Preserve an accessible audit/history view and provide a way to report calculation discrepancies.

## Later AI and camera UX

- Display the transcript/recognized command and extracted entities before a financial write.
- Provide "Edit", "Confirm", and "Cancel" actions; apply D057 to the consolidated preview. Voice can confirm routine entries. Settlements and financial corrections require on-screen confirmation.
- Explain uncertainty and ask a clarification question when a player, game, amount, or unit is ambiguous.
- Show CV confidence and manual correction controls. Mark low-confidence output as unverified.
- Explain when audio/image data is sent to a service and whether it is retained; follow the consent policy.

## Accessibility and localization

- Target WCAG 2.2 AA for web: keyboard support, visible focus, semantic headings/controls, screen-reader labels, adequate contrast, reduced motion.
- Use native accessibility APIs and dynamic type on iOS/Android.
- Respect locale for date/time and number display, but keep API values invariant. Do not assume currency from locale.
- Design voice and text fallback paths; do not make speech required.

## Usability acceptance criteria

- A new user can tell which data is saved and which amounts are provisional.
- A user can complete every core workflow without voice, camera, or color-only cues.
- Before a settlement confirmation, the full transfer list and total are visible and accessible.
- Narrow-screen layouts do not require horizontal scrolling for core tasks.
- Realtime updates identify changed data and preserve a safe route to authoritative state.

## MVP interaction details

- Start with group selection, three sign-in methods and profile linking. Distinguish membership invitations from future scheduled game invitations. Show local group time, game currency and active role.
- Offer +0.5 and +1, timestamped history and reversal. Distinguish blank returns from explicit zero. Show restored chips on rejoin separately from new purchases. Preview the consequences of removal.
- Show expense items, payers, selected contributors and overrides in expense history. The settlement summary has poker result, **one net expense line**, separate adjustment and final result. Require a reason for discrepancies and reopening.
- Display all proposed transfers to the organizer. Identify preserved custom lines after recalculation. Require explicit confirmation. Offer authorized manual sharing and label revised versions. Do not show paid flags.
- Show poker-only charts and accessible data tables with D040–D041 filters and metrics. Apply own-only defaults. Show pending entry approvals separately from committed balances. Display Original poker, Adjustment and Corrected poker side by side with signed values. Offer a Corrected (default) / Original selector. Label charts and statistics with the active basis and preserve filters when switching (D143–D144).
- When disconnected, indicate stale state and disable MVP operations requiring connectivity. Later offline screens show queued entries, conflicts and provisional previews. Require successful online sync before finalization.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
