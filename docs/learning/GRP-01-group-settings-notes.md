# GRP-01 group settings notes

## Concepts and trade-offs

- Authentication identifies an account; the server must check current group
  membership and delegated permissions for each settings change. Hiding a web
  control is not authorization.
- Currency changes require a newly entered amount and affect future games only.
  Existing game currency, amount, time zone and UTC start are snapshots.
- A group stores the creator-device time zone, while timestamps remain UTC.
  A PostgreSQL integration test checks known spring and autumn transition
  instants using the persisted zone and .NET time-zone conversion. The product
  does not yet display game-local times, so its rendering remains unverified.
- Settings and profile updates carry a version. Rejecting stale edits avoids
  silently overwriting another organizer's changes.
- Owners and active organizers may create and edit accountless profiles, as the
  user confirmed for this task. Account/profile linking is a separate workflow.

## Debugging lesson

The browser journey and API integration tests serve different purposes: the
former uses synthetic responses to exercise the UI, while the latter uses
synthetic JWTs and disposable PostgreSQL databases to exercise authorization
and persistence. Neither proves live-provider token issuance or JWKS retrieval.
Separately, the user confirmed a live local organizer-to-player journey using
seeded memberships. The reviewer did not personally observe that journey.
