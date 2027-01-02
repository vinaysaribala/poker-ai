# ADJ-03 adjustment reversal learning notes

## Compensation and authorization

A reversal appends a compensating entry rather than rewriting the original.
That preserves the original amount, reversal reason and actor for audit.
Authorization follows the affected entry: adjustment permission covers an
adjustment, while a linked return also needs transaction-reversal permission.

## Versions and uncertainty

A successful command changes the game version once and invalidates drafts
based on the previous version. The version and command key solve different
problems: the version prevents stale new writes; the key recovers the original
receipt after a response is lost. A denied retry or an ordinary conflict does
not prove that an earlier request failed. Only the server's explicitly
verified stale-uncommitted outcome permits discarding an uncertain request.
Queued browser work must recheck its initiating identity after asynchronous
boundaries. A confirmed version should invalidate dependent views immediately,
even when a subsequent read fails.

## Integration boundary

The local tests exercise individual invalidation and adjustment paths, not the
complete T12–T13 participation, settlement and reporting journeys. Those
downstream checks must be verified separately.

[Local evidence](../progress.md#adj-03-local-reversal-evidence)
