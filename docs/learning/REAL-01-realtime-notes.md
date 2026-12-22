# REAL-01 realtime synchronization learning notes

## Concepts

- SignalR group membership is a delivery mechanism, not authorization. The hub
  checks the active member and requested game scope before each subscription;
  permission changes remove tracked subscriptions before notifying the client.
- The transactional outbox closes the gap between committing a database change
  and publishing its notification. The dispatcher is at-least-once: a crash
  after send but before outbox deletion can repeat an event.
- Realtime messages contain resource identifiers and versions, not a second
  copy of business state. Clients refetch REST data on events and reconnect so
  missed or duplicated notifications converge to the server's view.

## Trade-off and debugging lesson

The API-hosted dispatcher and subscription coordinator are process-local under
D142; multi-instance fan-out and a SignalR backplane remain deferred. This keeps
the MVP topology small, but it is not scale-out evidence.

Initial page data loading must remain independent of successful SignalR
negotiation. Browser E2E testing without a running API exposed that coupling:
the realtime connection failed and profile data was never fetched. REST loading
now starts independently; after a successful subscription the client also
refetches once to close the race between that initial request and joining the
SignalR group. Realtime then provides subsequent invalidation and reconnect
resynchronization. Separately, game notifications must use the version after
EF persistence has applied its row-version increment, so the outbox event
matches the authoritative row.

The review exposed two additional ordering boundaries. Initial and realtime
refreshes now share a queue, while game results merge by ID and row version so
a delayed response cannot replace a newer write. Permission changes first
remove every affected connection from the server's delivery lookup; transport
cleanup then runs independently for each operation, with failures logged.
Client access-change callbacks check their originating scope before clearing
data and again before applying a delayed group-list response.

## Synthetic walkthrough

1. Connect an authorized synthetic member to one group and one game. Confirm
   that a different group or a game outside that group cannot be subscribed to.
2. Change group/game state through the API. Confirm the outbox entry is
   delivered with identifiers and versions, and the client reloads state from
   REST rather than applying the event as a mutation.
3. Drop a notification, reconnect, and confirm the client rejoins only after
   authorization and resynchronizes. Revoke membership while connected; verify
   the client is evicted and a later reconnect is denied.

This walkthrough describes the local synthetic integration coverage. It does
not demonstrate hosted scale-out, production performance or live identity
provider behavior.
