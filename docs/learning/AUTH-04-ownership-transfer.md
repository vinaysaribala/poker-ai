# AUTH-04 ownership transfer learning notes

## Concepts and trade-off

Authentication identifies an account; current membership, delegated permission
and explicit recipient acceptance determine eligibility to transfer ownership.
A request is not a transfer and inactivity is not consent. Group locking and a
fresh eligibility check serialize decisions; the audit, role changes and realtime
outbox commit together. PostgreSQL's deferred one-owner check allows the two role
updates within one transaction without allowing an ownerless active group at commit.

The local synthetic gate permits testing the state machine before selecting and
verifying a recovery provider. It does not implement D147 recovery or prove that
the account is controlled by its legitimate owner.

## Debugging lesson

Live refresh must not replace an unsaved settings draft or silently give it a
newer concurrency version. Preserve the draft's original version so a conflicting
save fails rather than overwriting a concurrent change.

See [evidence and remaining gates](../progress.md#auth-04-local-ownership-transfer).
