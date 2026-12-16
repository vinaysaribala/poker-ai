# API design

## Status and conventions

The legacy app has no HTTP API contract. The following is a proposed versioned contract, not an implemented endpoint list. Exact routes, authentication, and financial payloads depend on approved requirements.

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
| Financial entries | Append buy-in, return, expense, or approved adjustment; retrieve history |
| Settlements | Calculate proposal, retrieve proposal, confirm/cancel proposal, record approved manual transfer |
| Statistics | Query scoped settled-game/player statistics with explicit formula/version |
| AI commands | Submit text/audio-derived command context; receive intent/proposal or grounded answer |
| Vision | Submit authorized image for transient recognition; receive candidate chip counts/confidence |

Prefer explicit commands for state transitions, such as confirming a settlement, rather than overloading generic `PATCH` with hidden financial effects.

## Settlement confirmation pattern

1. `POST /games/{gameId}/settlement-proposals` requests a deterministic proposal using current server state and an approved ruleset.
2. Response includes proposal id, game version, ruleset version, payer/payee/amount/currency lines, explanation, and expiry/state as defined.
3. Client presents the exact transfer set.
4. `POST /games/{gameId}/settlement-proposals/{proposalId}/confirm` includes idempotency key and expected game version.
5. Server reauthorizes, revalidates the preview against current state, and commits atomically or returns a stale-version conflict.

Do not expose an endpoint that accepts arbitrary client-calculated final balances.

## Realtime contract

Use an authenticated SignalR hub (or approved equivalent) with game-scoped subscriptions. Candidate event envelope:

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

## Open decisions

Identity and token issuer/audience; participant share/invite flows; command-vs-resource route style; decimal wire format; pagination/filter semantics; API version support; upload strategy; request/response retention; exact realtime guarantees; and whether a gateway is needed at initial scale.
