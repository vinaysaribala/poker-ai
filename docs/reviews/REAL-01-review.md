# REAL-01 validation

## 2026-12-22 — Codex independent review

Working tree based on `78440df`. API-01, AUTH-02, DB-01 and GAME-01 have
local completion evidence. Reviewed FR-12, AC-REAL-01 and TC-REAL-01 for
the single-process API, PostgreSQL outbox and immediate-game client.

### Findings

- **REAL01-R01 · P1 · Open — Older results overwrite newer state.**
  `web/src/pages/ImmediateGame.tsx:158–181` starts the initial REST load
  outside the realtime refresh queue. Both results pass the same group
  generation check. An isolated Playwright probe held the first games GET
  (Active, version 1), invoked the refresh callback with Finalized version 2,
  observed Finalized, then released the first response. After network idle
  the heading reverted to Active. The probe used synthetic auth, REST and
  a stub connection. Serialize or order refreshes while keeping initial
  REST independent of hub availability. Guard write responses too, including
  deduplicating create results by ID at line 261. Test reversed response order.
- **REAL01-R02 · P1 · Open — Partial eviction on notification failure.**
  `backend/src/Poker.Api/Realtime/RealtimeSubscriptionCoordinator.cs:192–231`
  removes one connection at a time after the membership commit, awaiting
  transport calls before processing the next connection. If the first removal
  or AccessChanged send throws, later sessions remain in the dictionary used
  for publication after the gate releases. This is a code-inspection finding.
  Evict all affected subscriptions from the delivery lookup before awaiting
  transport work. Isolate cleanup failures and test two sessions with a
  failing first notification and subsequent group and game publication.
- **REAL01-R03 · P2 · Open — Stale access callbacks can reset another scope.**
  `web/src/pages/ImmediateGame.tsx:182–205` clears the current selection
  without checking the originating scope and applies the group list after
  awaiting REST without rechecking the session. A delayed denial from A
  can clear B, or a previous account's response can repopulate the list
  after sign-out. Check scope on entry and invalidate outstanding responses
  on account changes. Test both delayed paths.
- **REAL01-R04 · P2 · Open — Formatting check fails.**
  `backend/src/Poker.Api/Realtime/IRealtimeSubscriptionCoordinator.cs:1`
  and `backend/src/Poker.Api/Realtime/RealtimeResourceChanged.cs:1` report
  ENDOFLINE. Normalize affected task files to LF and rerun scoped format.

### Acceptance and checks

AC-REAL-01 fails client convergence in R01. Ordinary revocation and stale
reconnect denial passed, but R02 leaves the zero-delivery guarantee incomplete.
TC-REAL-01 covers server scope, concurrency, missed updates and reconnect.
Live browser-to-hub integration, hosted CI and production were not verified.

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 53/53
  with disposable PostgreSQL 16, removed afterward.
- `npm.cmd --prefix .\web run test` passed 63/63.
- From web, `node node_modules/@playwright/test/cli.js test` passed 26/26
  using temporary Vite on port 4173. Hub negotiation returned 502 without
  a running API. These tests exercised fallback behavior.
- `npm.cmd --prefix .\web run typecheck` passed. `npm.cmd --prefix .\web run lint`
  reported one Fast Refresh warning at ImmediateGame.tsx:64.
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  exited 2 for the 20 modified and new backend C# files.
- `git diff --check` passed for tracked changes.

**Not ready.** R01–R04 remain open. The recorded completion status was left
unchanged. No fixes authorized.

## 2026-12-22 — Codex independent revalidation

Working tree based on `78440df`. Local AC-REAL-01 and TC-REAL-01 functional
checks passed for the tested single-instance configuration.

- **REAL01-R01 resolved.** ImmediateGame.tsx:28–42,175–190 serializes
  refreshes and merges game versions. Repeated the synthetic Playwright
  probe with the initial Active GET held while requesting a refresh. Only
  one GET was outstanding before release. The second returned Finalized,
  which remained visible after network idle. Delayed write tests passed.
- **REAL01-R02 resolved.** RealtimeSubscriptionCoordinator.cs:193–230
  evicts all matching subscriptions before transport cleanup. Both removal
  and notification failure tests passed with two affected sessions and
  an authorized observer. Reconnect and cross-group tests also passed.
- **REAL01-R03 resolved.** ImmediateGame.tsx:204–224 guards scope before
  clearing state and after the group fetch. Delayed denial after switching
  groups and delayed response after sign-out tests passed.
- **REAL01-R04 · P2 · Open.** Current verification contradicts the scoped
  format pass recorded in progress. Git reports CRLF in both files below.
  Normalize these two files to LF and rerun the focused check.

### Validation

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 55/55
  with disposable PostgreSQL 16, removed afterward.
- `npm.cmd --prefix .\web run test` passed 69/69.
- From web, `node node_modules/@playwright/test/cli.js test` reported 26/26
  passed on temporary Vite port 4173. The wrapper exited 1. Playwright's
  last-run record confirmed passed with zero failed tests. Hub negotiation
  returned 502 without the API. This tests fallback, not live browser SignalR.
- `npm.cmd --prefix .\web run typecheck` passed. `npm.cmd --prefix .\web run lint`
  reported one Fast Refresh warning at ImmediateGame.tsx:80.
- Scoped format over 21 changed/new C# files exited 2. Repeating
  `dotnet format backend/Poker.slnx --verify-no-changes --no-restore --include backend/src/Poker.Api/Realtime/IRealtimeSubscriptionCoordinator.cs backend/src/Poker.Api/Realtime/RealtimeResourceChanged.cs`
  confirmed 55 ENDOFLINE diagnostics and exit 2. `git diff --check` passed
  for tracked changes. Both affected files are untracked.

**Not ready for closure.** R04 remains open. Hosted CI, live browser-to-hub
behavior and production were not verified. No implementation or status edits.

## 2026-12-22 — Codex follow-up revalidation

Working tree based on `78440df`. AC-REAL-01 and TC-REAL-01 passed for the
tested single-instance configuration. R01–R03 remain resolved. Regression
coverage includes ordered refreshes, stale callbacks, concurrent updates,
cross-group denial, missed-update recovery, multi-session eviction during
transport failures and denial after reconnect.

**REAL01-R04 resolved.** Git reports LF for both affected files. The previous
55 diagnostics did not recur. Both checks exited 0.

- `dotnet format backend/Poker.slnx --verify-no-changes --no-restore --include backend/src/Poker.Api/Realtime/IRealtimeSubscriptionCoordinator.cs backend/src/Poker.Api/Realtime/RealtimeResourceChanged.cs`
- `dotnet format .\backend\Poker.slnx --verify-no-changes --no-restore --include $files`
  with all 21 changed or new backend C# paths.

### Other checks

- `dotnet test .\backend\Poker.slnx -c Release --no-restore` passed 55/55
  on disposable PostgreSQL 16. The temporary container was removed.
- `npm.cmd --prefix .\web run test` passed 69/69.
- From web, `node node_modules/@playwright/test/cli.js test` passed 26/26
  with temporary Vite on port 4173. Synthetic browser credentials received
  HTTP 401 on hub negotiation. Browser tests exercised fallback. Authenticated
  SignalR behavior was covered separately by backend integration tests.
- `npm.cmd --prefix .\web run typecheck` and
  `npm.cmd --prefix .\contracts\typescript run check` passed.
- `npm.cmd --prefix .\web run lint` reported one Fast Refresh warning at
  ImmediateGame.tsx:80. `git diff --check` passed for tracked changes.

**Ready with caveats.** All four findings are closed. Authenticated live
browser-to-hub operation, hosted CI and production remain unverified.
Implementation and task status unchanged.
