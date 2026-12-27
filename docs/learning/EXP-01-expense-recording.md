# EXP-01 expense recording learning notes

## Concepts

The game currency determines how to parse an expense. USD and INR currently
use two decimal places. Convert the entered string to integral minor units on
the server rather than through browser floating-point arithmetic; reject
unsupported precision and amounts outside the approved D085 boundary.

An expense has one payer and a set of contributors. D093 always includes the
payer once, even if the submitted selection omits them. The persisted
contributors are ordered by original join order for later allocation, but this
task does not calculate shares or claim T11/T14 allocation evidence.

## Trade-off

The expense and its contributor references are committed with the existing
versioned, idempotent financial command, audit and realtime outbox. The
transaction explicitly allows only contributor rows attached to a newly
appended expense. Database foreign keys keep both ends in the same game.
Explicit selections are recorded now; inherited defaults and overrides are
owned by EXP-02.

The browser temporarily saves the exact pending request for a lost-response
retry. It warns against sensitive notes, scopes retry data to account, group
and game, and clears it after a definitive result. A denied replay cannot
prove whether an earlier attempt committed. If the game version changes while
an expense draft is being edited, the editor blocks submission until the
organizer reviews the updated payer and contributor choices; accepting the
refresh explicitly removes selected contributors who are no longer present.

Expense text validation rejects embedded NUL characters before the database
write. PostgreSQL character columns cannot store NUL, so treating it as a
validation error keeps the request on the normal client-visible 400 path and
avoids leaving an unsavable command to retry.

## Debugging lesson

Testing a 100-cent expense with three contributors verifies the exact input
and payer membership, not the later 34/33/33 shares. Keeping those assertions
separate prevents a component test from being mistaken for integrated
allocation evidence. The migration also rejects downgrade when expense data
exists instead of silently discarding it.

The independently reviewed component-ready gate allows PART-01 and, once its
other prerequisites are met, EXP-02 to build on expense recording. It is not
final task acceptance: T11 allocation, defaults, overrides and removal,
integrated T14 expense balances and hosted CI remain required and unverified.

[Local implementation evidence](../progress.md#exp-01-implementation-evidence)
