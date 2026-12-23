# TXN-01 financial transaction notes

- A PostgreSQL transaction commits the version, ledger, audit, retry result and
  outbox together; a failure at any stage rolls them all back.
- An idempotency key names a command in an actor/game scope. A fingerprint
  detects changed requests, while a stored result makes lost-response retries
  return the original outcome. Authorization runs again on every retry.
- The game version can invalidate future previews, but only if their eventual
  consumers compare it with their source version.
- A committed outbox record is not proof of client synchronization. The
  synthetic end-to-end test holds the dispatcher until it verifies the
  committed event, then observes the same event ID at a SignalR client.
  At-least-once delivery means counting logical event IDs, not assuming only
  one physical delivery. LED-01 must still verify its actual financial
  workflow; SET-05 must verify preview invalidation, stale rejection and
  regeneration. Neither downstream check has passed.
- A response can be lost after commit. A test-controlled gate before aborting
  the HTTP response makes that ordering observable without guessing from timing.
- The earlier ledger index allowed only one actor/key pair. Linking entries to
  commands preserves legacy uniqueness while allowing a scoped command to
  create several entries. The old schema cannot always represent those entries,
  so a downgrade after writes may fail safely rather than discard history.
- Debugging lesson: test failures between individual writes against real
  PostgreSQL, not just exceptions before or after a transaction.
