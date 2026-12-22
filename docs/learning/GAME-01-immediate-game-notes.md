# GAME-01 learning notes

## Concepts

- The game is an aggregate with a snapshot of the group currency, time zone and
  buy-in settings. Later group settings changes do not rewrite a created game.
- Lifecycle transitions belong at the server boundary. A stale game version or
  an invalid state transition is rejected instead of trusting the web client.
- Roster join order is stored explicitly so host and participation changes remain
  deterministic. Audit events preserve which actor changed the game and at which
  resource version.

## Trade-off

The immediate implementation keeps the existing `Active`, `Finalized` and
`Archived` entity states and adds end/archive restore metadata. Buy-in and
settlement operations remain outside this task; finalization therefore requires
two participants but does not claim to reconcile financial state.

## Debugging lesson

Minimal API DELETE routes cannot infer an expected-version request body safely.
The participant-removal route uses an explicit query version instead, matching
the optimistic-concurrency contract used by the mutating commands.

## Lifecycle diagram

```mermaid
stateDiagram-v2
    [*] --> Active: Create (game starts immediately)
    Active --> Active: Add or remove participant
    Active --> Finalized: End (at least two participants)
    Finalized --> Active: Reopen
    Active --> Archived: Archive (remember Active)
    Finalized --> Archived: Archive (remember Finalized)
    Archived --> Active: Restore remembered state
    Archived --> Finalized: Restore remembered state
```

Each write requires authorization and the current game version. Invalid
transitions, stale versions and writes to archived games are rejected. There is
no second start transition: creation starts the game, so another start request
is invalid. Restore returns to the saved lifecycle state; it does not implicitly
reopen a finalized game.

## Synthetic lifecycle walkthrough

1. In a disposable group, set synthetic defaults such as USD, UTC, a $10 buy-in
   and 1,000 points per buy-in. Create a game with synthetic profiles for
   Organizer, Player A and Player B. The game starts Active and records its
   applicable settings snapshot.
2. Change the group defaults, then reload the game. Confirm its currency, time
   zone, buy-in amount and points remain the original snapshot. Add or remove
   participants while Active and confirm the roster persists after refresh.
3. End the game with both participants present. Confirm the game becomes
   Finalized and remains Finalized after refresh. Archive it and restore it;
   confirm restore returns it to Finalized with the same roster and settings.
4. Reopen it through the authorized operation and confirm it returns to Active.
   Try a duplicate start, an invalid transition, a stale version and a write
   while archived; each must be rejected without an unintended state change.

This walkthrough uses synthetic identities and settings only. It demonstrates
game lifecycle and snapshot behavior; it does not exercise buy-ins, ledger
entries, payments or settlement.
