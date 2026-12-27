# EXP-02 expense allocation learning notes

## Concepts

Financial splits should use integer currency minor units, not browser floating
point. For an expense total, divide by the number of unique contributors; assign
the remaining units to eligible contributors in original game joining order.
The payer is added exactly once before calculation, and the final shares must
sum to the recorded expense.

An expense also records whether it follows game defaults or is a custom
override. Changing defaults recalculates only default-linked expenses. The
server computes and persists each share so a client cannot submit a different
allocation from the one used by later financial calculations.

## Trade-off

The contributor table stores each share alongside its participant reference.
Game defaults use a separate relational table, and a per-expense marker
distinguishes inherited splits from overrides. A versioned financial command
updates defaults, linked shares, audit metadata and realtime state atomically.
The migration marks old expense splits as overrides and backfills their shares
in the approved joining order. New games start without defaults, avoiding an
implicit policy about who should be selected.

## Debugging lesson

A migration test that starts directly at the newest schema cannot prove that
existing expenses are preserved. The useful check starts at EXP-01, inserts a
synthetic 100-cent expense with three contributors, upgrades to EXP-02 and
verifies the backfilled 34/33/33 snapshot and override marker.

The T11 allocation and T14 signed-rounding path are locally covered. Full
G02–G05 simulation parity and participant removal/rejoin application remain
unverified; those transitions depend on REC-01.

[Local implementation evidence](../progress.md#exp-02-implementation-evidence)
