# API design

## Status and conventions

The legacy app has no HTTP API contract. This document describes the proposed versioned product API, with the currently implemented subset listed below. TECH-05 selects REST and OpenAPI with generated TypeScript contracts. Unimplemented route names and wire representations remain proposals.

- Base path proposal: `/api/v1`.
- JSON over HTTPS; stable error shape using RFC 9457-style problem details.
- Explicit DTOs; never bind persistence entities directly.
- Decimal values serialized as invariant decimal strings where client precision or JSON-number interoperability is a concern; confirm client conventions.
- Use resource ownership checks on every request.
- Use ETags/version tokens for concurrent game edits and idempotency keys for retryable financial writes.

## Candidate resources and operations

| Resource | Candidate operations |
|---|---|
| Profiles | `GET/POST /profiles`, `GET/PATCH /profiles/{id}`, archive according to history policy |
| Games | `GET/POST /games`, `GET/PATCH /games/{id}`, lifecycle transition operations |
| Participants | Add/remove participant subject to history policy; retrieve participant state |
| Financial entries | Append buy-in, return, expense, reversal or approved adjustment; retrieve history |
| Settlements | Calculate proposal, retrieve proposal, confirm/cancel proposal, maintain custom instructions |
| Statistics | Query scoped settled-game/player statistics with explicit formula/version |
| AI commands (later) | Submit text/audio-derived command context; receive intent/proposal or grounded answer |
| Vision (later) | Submit authorized image for transient recognition; receive candidate chip counts/confidence |

Prefer explicit commands for state transitions, such as confirming a settlement, rather than overloading generic `PATCH` with hidden financial effects.

## ADJ-01 manual adjustment slice

Authenticated organizers can read `GET /api/v1/groups/{groupId}/games/{gameId}/adjustments`
and, with financial-adjustment permission, use `POST` on the same path. The
read model presents poker-only original, active adjustment and corrected points
separately, along with attributable adjustment history. Players can read the
full view only for games in which their linked profile participates; they
cannot write adjustments. Responses are `no-store`.

The command requires a positive whole-point quantity, reason, current game
version and idempotency key. The server derives the sign and enforces the
remaining discrepancy and break-even caps. Every participant needs an explicit
active return and there must be at least two participants. The organizer
explicitly selects independent provenance or supplies a specific active return
of the same participant. Reversing a linked return also reverses its linked
adjustments; a reversal that would make adjusted returns negative is rejected.
Manual commands use the same explicit stale-uncommitted retry outcome
described below for Auto Adjust confirmation.
The discrepancy is `null` until there are at least two participants with
explicit returns; results for a participant without a return are also `null`.
Examples are in [Groups.http](../backend/src/Poker.Api/Groups.http).
Settlement integration and historical statistics are not implemented by this
slice.

## ADJ-02 automatic adjustment preview

`GET /api/v1/groups/{groupId}/games/{gameId}/adjustments/auto-preview` requires
financial-adjustment permission for an active game. It returns the game version,
remaining discrepancy and each participant's current result, proposed signed
points and projected result. It uses corrected poker results before expenses,
whole-point largest-remainder allocation and original joining order for ties.
Every participant must have an explicit return. The response is `no-store`;
previewing creates no financial, audit or outbox entries. It includes a
server-protected proof bound to the actor, group, game, version and proposal.
New proofs contain a fixed-size fingerprint of all ordered preview lines and
are limited to 1,024 characters. Existing v1 proofs remain accepted within
their original size limit so saved requests can be retried.
Older API instances cannot read v2 proofs. A mixed-version deployment
requires a separate reader-compatible release before v2 issuance, or a
coordinated atomic rollout. Shared data-protection keys remain a separate
hosting requirement.

`POST /api/v1/groups/{groupId}/games/{gameId}/adjustments/auto-confirm`
requires that proof, the reviewed version, a reason, an idempotency key and an
explicit independent or active-return relationship for each nonzero proposal.
The server rechecks permission, version, proposal and limits, then records all
adjustments, audit and realtime outbox atomically. Stale previews fail; an
uncertain retry must use the exact same request and key. Preview and adjustment
confirmation remain separate from settlement confirmation. An authorized exact
retry can recover an already committed receipt even if the instance cannot read
the proof; a new write still requires a valid proof. A rejected retry does not
establish that an earlier uncertain attempt failed, except for a `409`
problem with type `urn:poker-ai:adjustment:stale-uncommitted`. After checking
current authorization and existing command keys, the server returns this
type only when the authenticated actor's command is absent and the game
version is strictly newer than the requested version. This also applies when
an instance cannot read the preview proof. An exact committed retry still
returns its receipt; a key mismatch or an ordinary conflict is not proof of
non-commitment. Clients may discard only the explicitly stale saved request,
then refresh and review before creating another. Local data-protection key
behavior is not evidence of multi-instance or hosted key availability.

## ADJ-03 adjustment reversal

The existing `GET` and `POST /api/v1/groups/{groupId}/games/{gameId}/reversals`
routes include adjustments. The history reports the reversal actor, and each
entry reports whether the current actor can reverse it. An organizer with
financial-adjustment permission may reverse another organizer's adjustment;
other transaction reversals still require transaction-reversal permission.
Reversing a return with linked adjustments requires both permissions. The
command requires a reason, expected game version and idempotency key, and
rejects finalized games. It retains the original entry and records the
compensation, audit, version advance and realtime notification atomically.
Draft settlement proposals are invalidated; applicable manual instructions
are retained.

An uncertain request must be retried with the same body and key. After
checking current authorization and existing command keys, the server returns
the `409` problem type `urn:poker-ai:reversal:stale-uncommitted` only when
that actor's command is absent and the game version is strictly newer. An
authorized exact committed retry returns its original receipt. An ordinary
conflict or a denied retry does not establish that an earlier request failed.
The web client persists the pending request for the actor, group and game and
coordinates attempts across tabs; a definitive stale result permits refresh
and review before a new command. Queued reversal attempts are cancelled on
unmount and retain the initiating actor. Confirmed reversal versions invalidate
older adjustment views immediately, before the game refresh succeeds.
Settlement and reporting integration remain separate work.

## Implemented AUTH-02 routes

- `GET /api/v1/groups/{groupId}/access` returns the authenticated member's current
  role, effective organizer permissions, entry mode and allowed operations.
- `PUT /api/v1/groups/{groupId}/members/{memberAccountId}` replaces an existing
  non-owner member's role and organizer permissions. Both fields are required;
  `organizerPermissions: null` selects the D126 default for an organizer.
- `DELETE /api/v1/groups/{groupId}/members/{memberAccountId}` revokes a member.
- `DELETE /api/v1/groups/{groupId}/membership` lets the authenticated member leave.

These routes require a validated bearer token and an active group membership.
JWT validation reads `Authentication:Authority`, `Authentication:Issuer` and
`Authentication:Audience`; stable identity is the validated issuer/subject pair,
never email. Membership changes are transactional and audited. See the checked
[OpenAPI contract](../contracts/openapi/poker-api-v1.json); later product resources
remain proposed. In an ownerless archived group, members retain authorized reads
but cannot change group data. An active non-owner may still leave; this revokes
only that member's access and does not alter group records.

## AUTH-04 local-only ownership transfer routes

Authenticated routes under `/api/v1/groups/{groupId}/ownership-transfers`
require Development and `OwnershipTransfers:EnableLocalSynthetic=true`;
otherwise they return 503. They are rate limited and use `no-store`.
`GET /` lists eligible recipients and visible requests, `GET /{transferId}`
reads a visible pending request, `POST /` creates one with `recipientAccountId`,
`POST /{transferId}/decision` accepts an explicit `accept` boolean, and
`DELETE /{transferId}` cancels. Current group membership, delegated authority
and recipient eligibility are checked server-side; stale or replayed decisions
return 409. See [local setup](local-development.md#auth-04-local-ownership-transfers).
These routes do not implement recovery or prove verified account access.

## AUTH-03 local-only invitation routes

This approved partial implementation requires Development plus
`Invitations:EnableLocalCapture=true`; otherwise the authorized routes return 503,
including in Production. It is not a production provider or a D147 method-linking
API. See [local setup](local-development.md#auth-03-local-invitation-capture).

- `GET/POST /api/v1/groups/{groupId}/invitations` lists management state or creates
  a single-use invitation. `GET/DELETE` on `/{invitationId}` reads non-secret
  metadata or revokes the invitation, blocking pending acceptance.
- `PUT /api/v1/groups/{groupId}/invitations/policy` sets
  `requireEmailApproval` for the owner only. Supply the group's current
  `expectedVersion`; a stale version returns 409. Success returns the new
  `settingsVersion` so the settings editor can preserve its unsaved draft.
- `POST /api/v1/invitations/accept` explicitly accepts `{ token, claimProfile }`.
  A link becomes consumed and pending approval. An addressed invitation requires
  separate email proof bound to that signed-in account; accepting a forwarded
  invitation alone grants nothing.
- `POST /api/v1/invitations/verify` accepts `{ requestId, token }` for that
  separate synthetic mailbox proof. Default verified-email membership is
  automatic only after this explicit step unless group policy requires approval.
- `POST /api/v1/groups/{groupId}/invitations/requests/{requestId}/decision`
  handles membership. Legacy profile claim submission or approval returns
  503. Only an owner can reject a pending legacy claim.

Management requires current `ManageMembers` authorization in an active group;
acceptance/proof require a validated issuer/subject identity, not existing
membership. Unknown, expired, revoked or consumed invitation secrets return the
same 404. Conflict/replay, forbidden, validation, throttling and disabled routes
return 409, 403, 400, 429 and 503 respectively. Responses use `no-store`.
All invitation routes share 20 requests per actor per minute. Server creation
and challenge limits are documented in local setup.

Creation returns a link secret once, or `token: null` for synthetic email queued
for capture. Lists and reads never return secrets or addresses. Only `.invalid`
addresses are accepted. Approval/profile/membership/audit/realtime changes are
transactional, and reactivated members receive Player rights rather than their
old organizer delegation. Sign-in-method linking has no enabled endpoint.

The [HTTP examples](../backend/src/Poker.Api/invitations.http) and
[generated contract](../contracts/openapi/poker-api-v1.json) cover these local
routes. Provider delivery/fallback, QR and live identity/linking proof remain
outstanding. AUTH-03 stays in progress.

## AUTH-07 local claim routes

The same local-only, authenticated, rate-limited, no-store routes now include
`POST /api/v1/claims/start` and `POST /api/v1/claims/verify`. A receipt ID
binds the current account to a single-use synthetic challenge. Verification
reports proof validity only. A verified match submits a pending case.

Under `/api/v1/groups/{groupId}/claims`, only the active owner can list
requests and read the code (GET), rotate the code (POST `/code`), replace
contacts (PUT `/contacts/{profileId}` with expected version), or decide
(POST `/requests/{requestId}/decision`). A new verified candidate set
invalidates the old decision ID. Conflicts require refresh and fresh proof
when necessary. See [local walkthrough](local-development.md#auth-07-synthetic-profile-claims).

Realtime delivery rechecks current membership and game participation.
Players receive no unrelated game changes or global group sequence.
Membership targeting identifiers stay server-side. Clients refresh via REST.

## GRP-01 group administration

Authenticated users can list and create groups at `/api/v1/groups/`; active
members can read `GET /api/v1/groups/{groupId}`. Group creation uses the
supplied device time zone and initializes USD 10 per 200 points. `PUT` on that
group replaces settings, requires the current `expectedVersion`, and returns
409 for a stale version. Changing currency requires an explicitly supplied new
amount; existing games retain their snapshots. The owner and organizers with
the delegated `ChangeGroupSettings` permission can update active groups.

`GET/POST /api/v1/groups/{groupId}/profiles` and `GET/PUT` on an individual
profile allow owners and active organizers to list and create accountless
profiles and edit accountless profiles. This organizer policy was explicitly
confirmed for GRP-01. Linked profiles cannot be edited through these routes;
profile updates require `expectedVersion` and reject stale edits. Linking and
claims remain separate. Archived groups are read-only. Responses
exclude account and contact identifiers. All mutations are audited.

## Settlement confirmation pattern

1. `POST /games/{gameId}/settlement-proposals` requests a deterministic proposal using current server state and an approved ruleset.
2. Response includes proposal id, game version, ruleset version, payer/payee/amount/currency lines, explanation, and expiry/state as defined.
3. Client presents the exact transfer set.
4. `POST /games/{gameId}/settlement-proposals/{proposalId}/confirm` includes idempotency key and expected game version.
5. Server reauthorizes, revalidates the preview against current state, and commits atomically or returns a stale-version conflict.

Do not expose an endpoint that accepts arbitrary client-calculated final balances.

## Required contract behavior · D081–D142

| Operation | Server response or constraint |
|---|---|
| Game setup and entry | Return effective settings, lock state, remaining capacity and exact points. Reject fractional points and unsafe values with field errors. |
| Rejoin or removal | Return affected reversals, expense changes and full instruction reset in the new game version. |
| Auto Adjust | Separate preview and confirmation. Bind reason, version, participants and signed points. Recheck eligibility on commit. |
| Settlement | Report conflicts and excess per custom line. Return consolidated instructions with version and revision warning. Reject stale confirmation. |
| Reports | Accept and echo the statistics basis, defaulting to corrected when omitted (D144). Apply archive filters, historical time boundaries and per-currency ROI. Return original poker result, signed adjustment and corrected result together in history and authorized personal CSV (D143). |
| Membership and privacy | Separate invitation acceptance, profile claim, disputed reassignment, leave, ownership acceptance and deletion confirmation. Include frozen-game warnings before deletion. |
| Sharing | Recheck consent at generation. Return only permitted content under [security rules](security-design.md). Never infer delivery. |

## Game buy-ins (LED-01)

Under `/api/v1/groups/{groupId}/games/{gameId}/buy-ins`, GET returns
the permitted participant totals and game settings. Players see their own
totals. Game lists and details show players only games they joined and
their own participant rows. For nonparticipating players, both detail and
ledger reads return 404. POST accepts `participantId`, integer `halves`, `expectedVersion` and
an Idempotency-Key header. Retry an uncertain result with the same key and
body, including the original version. Two halves equal one buy-in. The server
calculates points and exact amount text. Direct player entry is self-only.

PUT on the `/settings` suffix replaces amount text, even pointsPerBuyIn
and nullable capHalves with expectedVersion before financial activity.
The cap applies per participant across the game. A stale write requires a
refresh. GroupChanged prompts a fresh authorized read.

## Game returns (LED-02)

Under `/api/v1/groups/{groupId}/games/{gameId}/returns`, GET returns the
permitted participants' cumulative returned whole points, whether a return has
been recorded, and their derived buy-in-unit display. Zero points with
`hasRecordedReturn: false` means no return was recorded; an explicit zero return
has `hasRecordedReturn: true`. Players see only their own participant row; a
player who has not joined receives 404.

POST accepts `participantId`, `expectedVersion`, an `Idempotency-Key` header,
and exactly one of nonnegative integer `points` or decimal-string `buyInUnits`.
A new command must also specify `purpose` as `EarlyDeparture` or `Other`.
An authorized retry of a previously accepted legacy command without a purpose
must use its original body and key; it does not classify the historical entry.
Buy-in units must convert exactly to whole points under the game's positive
even ratio. Zero is an explicit return, not a missing value. Enforce the D085
per-player cumulative return limit, but do not cap returns at purchases or
group issuance. Whole points remain authoritative; a repeating buy-in-unit
equivalent is display-only and marked approximate.

Accepted returns append an immutable ledger entry through the shared financial
command transaction, advancing the game version and writing audit and realtime
outbox records atomically. Retrying an uncertain result uses the same key,
body and original version.

## Participant transition preview (PART-01)

POST to `/api/v1/groups/{groupId}/games/{gameId}/participant-transition-plans`
with an operation, its participant or late-join profile, and `expectedVersion`.
Removal and rejoin require a reason. The server authorizes and returns a
read-only plan with reversal, expense and draft-cancellation impacts; a stale
version returns 409. This is not a transition command. Applying a plan remains
the responsibility of REC-01, which must reauthorize and revalidate it.

## Realtime contract

Use an authenticated SignalR hub with game-scoped subscriptions. Candidate event envelope:

```json
{
  "eventId": "opaque-id",
  "gameId": "opaque-id",
  "version": 42,
  "type": "game.updated",
  "occurredAt": "UTC timestamp",
  "data": {}
}
```

Authorize subscription and each reconnection. Clients detect gaps by version and fetch an authoritative snapshot. Do not broadcast contact details or provider prompts.

## AI and vision contracts

- AI tool calls are internal typed commands, not arbitrary URLs, SQL, or direct database actions.
- Include authenticated user and authorized game context server-side; never trust a model-supplied identity.
- Mutation responses first return a preview requiring confirmation. Bind confirmation to exact arguments, actor, and game version.
- Vision response should carry model version, candidates, confidence, capture context, and review status. Do not accept client-supplied confidence as authoritative.
- Define upload limits, media type validation, malware controls, timeouts, and deletion after processing.

## Error and security behavior

- `400`: malformed/invalid contract; `401/403`: auth/access; `404`: absent or inaccessible resource according to disclosure policy; `409`: concurrency/idempotency/state conflict; `422`: domain policy violation; `429`: throttling; `5xx`: unexpected/transient dependency failure.
- Include field errors and a correlation id; omit stack traces, secrets, and sensitive provider responses.
- Use rate limits and request-size limits; protect against mass assignment and over-posting.
- Audit financial actions and settlement confirmation; avoid logging full audio, image, contact, or prompt payloads by default.
- Validate API and SignalR authorization with negative tests.

## Additional proposed operations and safeguards

- Scope profiles, games, reports, summaries and events to a group. Add membership, role configuration, profile claims, invitation redemption, approval requests and accepted ownership transfers (D042–D051, D075–D076).
- Add explicit commands for early return, rejoin, removal, reversal, expense contributor override, adjustment with reason, reopening with reason and archival. Deny deletion after any financial history (D009–D025, D036–D038).
- Return poker result, consolidated net expenses, separate adjustment, final amount, currency and version. Expose item history separately. Render individual or authorized group summaries for manual sharing. A revised summary identifies the superseded version. No MVP payment or automated settlement delivery endpoints.
- Proposed retry contract after authorization: identical actor, scope, key and payload replay the original success. Changed payload under the same key conflicts. Stale new commands fail without partial writes. Use a versioned snapshot on resync and remove revoked subscriptions.
- Offline replay, AI, voice and vision are later contracts. Bind a complete AI batch to one confirmation. Standalone vision has no ledger effect.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
