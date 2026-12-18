# DB-01 relational baseline learning notes

## Relational boundaries

EF Core maps explicit entities and constraints; PostgreSQL remains the
authoritative enforcement layer for uniqueness and foreign keys. The migration
baseline establishes group ownership, profiles, membership, games,
participants, financial entries and audit events without implementing later
financial use cases.

## Precision and concurrency

Use fixed scale for currency and integer quantities for points. Monetary and
point values must not pass through binary floating-point calculations. Database
constraints protect malformed rows, while application use cases remain
responsible for domain policy and authorization.

An explicit game row version provides optimistic concurrency. Idempotency keys
protect duplicate command effects at the database uniqueness boundary.

## Shared ownership version

Membership moves and archive changes update a group-owned `OwnerVersion`. The
database trigger locks source/destination groups in stable order and increments
both versions on owner moves. EF reloads affected group entities after a
membership save so a same-context sequence uses fresh versions rather than
creating false stale-context failures. A stale context still produces a database
concurrency conflict on an owner-version mismatch.

R07 overlap tests keep both transactions open, establish explicit Read Committed
or Repeatable Read snapshots and commit in move-first and unarchive-first orders.
Independent connections verify that no active group loses its owner.

## Migration debugging

EF Core migration SQL must use PostgreSQL's actual quoted column names in
check constraints and partial indexes. Lowercase names are not a portable
substitute for EF's Pascal-case column identifiers.

Disposable databases isolate migration and constraint tests. Rollback is a
reviewed migration target, not destructive manual schema editing. A migration
test should prove from-empty application and a complete rollback before data
exists.
