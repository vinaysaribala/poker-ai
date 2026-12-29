# AUTH-03 — Invitations and account/profile linking

## 2026-12-27 — Independent review by Codex

Reviewed the uncommitted local-only implementation on `feat/auth-03-invitations`
against `9938286`, including the new migration, store, endpoints, local
mailbox, web forms, tests and generated contracts. AUTH-01, AUTH-02 and
GRP-01 prerequisites have local evidence. See the [task card](../roadmap/implementation-backlog.md#auth-03--implement-invitations-and-accountprofile-linking)
and [local scope](../progress.md#auth-03-local-only-implementation-evidence).

### Open findings

1. **AUTH03-R01 · P1 · Profile verification can outlive the reviewed identity.**
   `web/src/pages/InvitationManager.tsx:22,49,96–118` tracks verification
   only by request ID. In isolated Chromium, checking verification, renaming
   the offered profile in the synthetic response and refreshing left the
   new name checked and approval enabled. The picker also presents identical
   labels for duplicate names. The request summary and decision in
   `backend/src/Poker.Application/Authorization/Invitations.cs:10–13`
   omit the reviewed profile version. In
   `backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs:226–237`
   approval checks link availability but cannot detect a rename since review.
   A manager can attach history without reconfirming the changed profile.
   Distinguish same-name profiles with a stable reference, bind verification
   to the reviewed profile ID and version, clear stale verification and
   reject a changed version atomically. Test duplicate names and a rename
   between review and approval, including no partial membership write.

2. **AUTH03-R02 · P2 · Policy changes leave the group editor stale.**
   `backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs:121–125`
   increments SettingsVersion. `web/src/pages/InvitationManager.tsx:48–49,81–88`
   refreshes only invitation management. The parent still submits its old
   version at `web/src/pages/GroupSettings.tsx:192–195`. In Chromium, after
   the owner changed email approval, Save settings sent version 1 when the
   synthetic server required 2. `backend/src/Poker.Infrastructure/Persistence/GroupStore.cs:67–70`
   rejects that mismatch. Synchronize the settings snapshot on policy
   success while preserving unsaved edits and detecting concurrent edits.
   Test saving both forms in sequence without reloading.

3. **AUTH03-R03 · P2 · Expired proof leaves no same-account recovery path.**
   By inspection, `backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs:147–150,170,191–195`
   rejects every existing account/invitation pair, including an unverified
   request whose 15-minute proof expired. A delayed local capture can
   therefore leave a still-valid seven-day invitation unusable for that
   recipient. `web/src/pages/Invitations.tsx:56–79` offers only verification
   for that pending challenge. Provide an explicit bounded reissue flow
   for an active invitation, invalidating the old proof, or clearly guide
   the recipient and manager through revocation and replacement. Test
   recovery after delayed capture while preserving revocation and replay checks.

### Acceptance

- **AC-AUTH-03 partially verified.** Local HTTP/PostgreSQL tests passed
  for expired, revoked and consumed secrets, explicit acceptance, account-bound
  proof, delegated approval, concurrency and linked-profile collision handling.
  R01 leaves a gap in the verified profile claim flow.
- **TC-AUTH-03 partially verified.** Synthetic capture failure and retry,
  neutral invalid-token responses, rate limits and disabled/Production
  behavior passed. Browser journeys intercept the API. They do not prove
  live authentication, provider delivery or provider fallback.
- Production email and abuse controls, D147 identity-method linking,
  QR presentation, retention enforcement, live end-to-end proof and
  hosted CI remain outside this local validation. No shared database
  migration, external email, cloud change or provider selection was performed.

### Validation evidence

- `dotnet test backend/Poker.slnx --no-restore -c Release` passed 182/182.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build`
  reported no pending changes.
- `npm.cmd --prefix web run test` passed 107/107.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix web run lint` and
  `npm.cmd --prefix contracts/typescript run check` passed. Lint retained
  existing warnings in ImmediateGame and ReversalsPanel.
- In an isolated LF copy, `dotnet format backend/Poker.slnx --verify-no-changes`
  passed. From its web directory, `npm.cmd ci --prefer-offline --no-audit --no-fund`
  and `npm.cmd run build` passed with a bundle-size warning.
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` passed 34/34,
  including desktop and phone AUTH-03 tests.
- Separate read-only Playwright checks via `node --input-type=module`
  against isolated Vite with synthetic auth and intercepted API responses
  reproduced R01 and R02. R03 is based on code inspection.
- `git diff --check` passed with line-ending warnings.

### Decision

**Not ready.** Resolve R01–R03 and rerun the affected checks before
accepting the local slice. Validation only. No fixes or status changes authorized.

## 2026-12-27 — Independent revalidation by Codex

Reviewed the remediated working tree on `feat/auth-03-invitations` against
`9938286`. This follow-up covers the approved local-only slice.

### Findings

- **AUTH03-R01 closed.** Duplicate names have distinct profile references.
  Repeating the Chromium rename scenario cleared verification and disabled
  approval. The API rejected missing, mismatched and stale reviewed identity
  details. The stale claim remained pending with no membership, profile link
  or approval audit event. Approval succeeded after a fresh review.
- **AUTH03-R02 closed.** After the policy update the browser submitted
  settings version 2 when version 2 was required and the save succeeded.
  Component tests retained unsaved edits. The API rejected a stale policy
  update with 409 and preserved the newer policy.
- **AUTH03-R03 closed.** Both forms explain revocation and replacement.
  The delayed-capture test rejected expired proof, revoked the original
  invitation, verified the replacement for the same account and rejected
  subsequent replay of both proofs.

### Validation evidence

- `dotnet test backend/Poker.slnx --no-restore -c Release` passed 185/185.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/Poker.Infrastructure --startup-project backend/src/Poker.Api --configuration Release --no-build`
  found no pending changes.
- `npm.cmd --prefix web run test` passed 111/111.
  `npm.cmd --prefix web run typecheck`, `npm.cmd --prefix web run lint` and
  `npm.cmd --prefix contracts/typescript run check` passed. The two existing
  lint warnings remain in ImmediateGame and ReversalsPanel.
- In an isolated LF copy, `dotnet format backend/Poker.slnx --verify-no-changes`
  passed. From its web directory, `npm.cmd ci --prefer-offline --no-audit --no-fund`
  and `npm.cmd run build` passed with a bundle-size advisory.
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` passed 34/34.
  Separate Playwright checks via `node --input-type=module` verified R01
  and R02 using synthetic identities and intercepted responses.
- `git diff --check` passed with line-ending warnings.

### Acceptance and decision

**Ready with caveats for the local-only PR.** AC-AUTH-03 passed on the
exercised local paths. TC-AUTH-03 passed for synthetic proof, replay,
enumeration, throttling, delivery failure and browser flows. No open
findings from this review. Full AUTH-03 remains in progress pending
provider validation, actual delivery and fallback, D147 identity controls,
QR presentation, retention enforcement, live end-to-end proof and hosted CI.
No application, task status or shared database changes made.

## 2026-12-27 — Organizer-reported localhost browser walkthrough

Codex recorded the user's two-account results on the AUTH-03 working tree
based on `9938286`. Evidence supplements the automated checks above.

- Membership-only link acceptance required approval. Used and revoked
  links were rejected. The player saw the group before linking and the
  active game after explicit profile approval. Buy-ins and returns showed
  only the linked player's information in read-only mode. Expenses and
  reversals returned 404. No direct reversal write was attempted.
- Synthetic mailbox proof succeeded and replay was rejected. With mandatory
  approval enabled, proof led to a pending request. Rejecting it preserved
  the existing membership. The applicant was already a member for these
  email cases, so new membership via email remains API-test evidence.
- R01 and R02 remain closed. Duplicate names were distinguishable, renaming
  cleared verification and disabled approval, and the test claim was rejected.
  Group settings saved after a policy change without a reload. R03 remains
  covered by automated expiry and replacement tests.

### Nonblocking observations

- **AUTH03-R04 · P3 · Open.** `web/src/pages/InvitationManager.tsx:110–112`
  shows a blank selection for Membership only. Render the empty option's
  label explicitly and verify it after switching back from a profile.
- **Cross-task UI follow-up · P2 · Open.** `web/src/pages/ReversalsPanel.tsx:72,192`
  shows a loading failure for a player denied ledger access. Handle the
  expected 404 consistently with Expenses while preserving genuine errors.
  This is separate from invitation authorization.

**Ready with caveats for the local slice.** External delivery, provider and
identity controls, QR, retention and hosted CI remain unverified. No fixes
or publication authorized by this walkthrough.

## 2026-12-27 — Approved UI follow-up by Codex

Working tree on `feat/auth-03-invitations`, based on `9938286`.

- **AUTH03-R04 fixed locally.** The picker displays Membership only initially
  and after switching back from a profile. The empty value still submits
  a null profile ID.
- **Cross-task Reversals observation fixed locally.** A 404 on the ledger
  read clears stale history and removes the section from both navigation
  layouts. If selected, it returns focus to Players. A 503 still shows a
  loading warning. Successful reads restore visibility, including read-only
  history. API permissions and write handling are unchanged.
- Both regression checks failed before the changes. Afterward,
  `npm.cmd --prefix web run test -- Invitations ReversalsPanel ImmediateGame`
  passed 20/20 and `npm.cmd --prefix web run test` passed 112/112.
  `npm.cmd --prefix web run typecheck` and `npm.cmd --prefix web run lint`
  passed with two existing lint warnings.
- In the isolated web copy, `npm.cmd run build` passed with the existing
  chunk-size advisory. `npm.cmd run test:e2e -- --workers=4 --reporter=list`
  passed 34/34, including delayed 404 fallback across 360, 768 and 1280
  CSS pixels. Browser responses were synthetic.

Pending independent revalidation. No task status or publication changes.

## 2026-12-27 — User verification of both UI fixes

The user confirmed both fixes on localhost. AUTH03-R04 and the restricted
Reversals navigation follow-up are closed for the reported browser cases.
The full task remains in progress under the provider and identity gates.
