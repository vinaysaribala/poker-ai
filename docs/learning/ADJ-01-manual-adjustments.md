# ADJ-01 manual adjustment learning notes

## Append instead of overwrite

Original poker result is returned points minus issued points. A separate signed
adjustment changes the corrected result without rewriting either entry.
Expenses affect neither poker-only result. A reversal marks an entry inactive
while retaining the original and the reason in history.

## Provenance and safe retries

The organizer explicitly identifies an adjustment as independent or links it
to a particular active return. A linked adjustment follows that return's
reversal; an independent adjustment remains. One surprising consequence is
that reversing a return can leave negative adjusted returns, so the reversal
must fail until the relevant adjustment is reversed.

The game version detects competing changes; the idempotency key identifies a
retry of the same command. They solve different problems. A lost response must
be retried with the same key and payload, not submitted as a new adjustment.
The server rechecks the discrepancy and participant cap inside the transaction
and writes the entry, audit and realtime event atomically.

## Confirming an automatic preview

Auto Adjust confirmation binds the displayed allocation to the actor and game
version. The server verifies the protected preview and recalculates the
allocation under the write transaction rather than trusting client values.
The proof protects a fixed-size fingerprint of the complete ordered preview;
the server compares it with the recalculated preview before staging entries.
This keeps proof size independent of the number of participants.
Each affected player needs an explicit relationship to a specific return or
an independent correction. The entire batch succeeds or fails together.
Preserve the exact request and idempotency key after an uncertain response.
Replay storage shares the batch's reason and actor instead of repeating them
for every participant. Larger batches use dedicated overflow storage; a
downgrade must not discard that data, because replay depends on it.
An authorized exact retry can return a committed receipt even if a different
instance cannot read the original proof. New writes still require proof
validation; a rejected retry alone does not resolve an earlier uncertain write.
The one exception is a distinct stale-uncommitted problem: under the group
lock, the server finds no command for the actor and key, checks for key
conflicts, and observes a strictly newer game version. Since game versions
advance monotonically, even a delayed original request cannot commit at its
old version. Only then may the client discard that retry; it must refresh the
game and require a new review. A generic conflict or lost access is not
equivalent evidence.

## Debugging lesson

When diagnosing a rejected adjustment, compare the current game version,
unreversed returns, signed active adjustments and the participant's
expense-free result. A preview or stale screen is not proof that a write
committed. Integrated settlement and statistics remain outside this slice.

[Local evidence](../progress.md#adj-01-manual-slice-evidence)
