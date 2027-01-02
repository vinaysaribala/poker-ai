# ADJ-03 independent validation

## 2026-12-31 — Codex review

Reviewed the working tree on feat/adj-03-reversals against e3ccbe7.
The ADJ-01 adjustment and ADJ-02 preview component prerequisites passed.
Scope included D111 authorization, reversal and command transaction,
contracts, audit, draft invalidation, UI recovery and regressions.

### Findings

**ADJ03-R01 — P1 open. A waiting reversal can submit under another account.**
In web/src/pages/ReversalsPanel.tsx:144–174 the actor check precedes the
asynchronous Web Lock. The callback still sends after unmount and takes
the token from the mutable session when the lock becomes available.
In Chromium, holding the lock, clicking Reverse entry, unmounting the panel,
changing the synthetic session account and releasing the lock produced a
POST using the second account's token. The retry scope still belonged to
the first account. If both have permission the server could attribute a
write to someone who never requested it. Cancel queued work on unmount
and recheck the initiating account after acquiring the lock, before saving
or sending. Test switching accounts while queued and preserve any existing
uncertain command belonging to the original account.

**ADJ03-R02 — P2 open. An old Auto Adjust preview remains actionable after
a confirmed reversal.** web/src/pages/ReversalsPanel.tsx:184–200 forwards
only expense receipts to the parent. In ImmediateGame.tsx:780–808 the
adjustment panel relies on the game refresh. With a version 1 preview
ready to confirm, a successful adjustment reversal at version 2 followed
by a game GET returning 503 left the version 1 preview visible and Confirm
Auto Adjust enabled until another update. The server still rejects stale
writes. Pass the confirmed version to the adjustment panel immediately,
hide older results and block confirmation until the corresponding game and
ledger refresh. Cover delayed and failed refresh without realtime delivery.

**ADJ03-R03 — P2 open. A reversal reason follows a different entry.**
In web/src/pages/ReversalsPanel.tsx:121–124,275–296 selecting another
participant clears the entry but retains the reason. Selecting another
entry also retains it. Chromium captured a request for Bob's adjustment
with the prior reason “Correct Alex”. This can put an unrelated explanation
in immutable audit history. Bind the unsent reason to its participant,
entry and reviewed version. Clear it when the target changes without
changing the saved payload for uncertain retries.

**ADJ03-R04 — P2 open. The UX-04 expense reversal fixture is incompatible.**
web/e2e/ux-04.spec.ts:92–102 omits per-entry canReverse, so the filter in
web/src/pages/ReversalsPanel.tsx:283 removes the expense option expected
at line 275. Supply the per-entry permission and the new reversal actor,
preferably using the generated ledger type. Recheck both viewports.
This is a fixture defect, not evidence of a failed live expense reversal.

### Validation

- In-memory Vite/Chromium probes via `node --input-type=module` in web
  used synthetic sessions and responses for R01–R03. The first probe
  needed a more specific participant selector. Corrected probes reproduced
  the issues. The probes observed UI state and outgoing requests only.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 149/149.
  `npm.cmd --prefix web run typecheck` and
  `npm.cmd --prefix contracts/typescript run check` passed.
  `npm.cmd --prefix web run lint` passed with warnings in ReversalsPanel
  and ImmediateGame.
- `$env:POKER_INVITATION_BROWSER='1'; dotnet test backend/Poker.slnx -c Release --no-restore`
  passed 295/295, zero skipped.
- `npm.cmd --prefix web run test:e2e -- adj-03.spec.ts ux-04.spec.ts --workers=1`
  passed both ADJ-03 cases. Both UX-04 cases failed at the expense picker.
- `python tools/check_docs.py` and `git diff --check` passed.

### Decision

**Not ready.** AC-ADJ-03 passed server checks for permission, required
reason, immutable history and a single version advance, including audit,
outbox and draft cancellation. End-to-end acceptance is blocked by R01–R04.
TC-ADJ-03 remains partial pending integrated T12–T13, stale settlement
and reporting checks at M3. Hosted CI remains unverified. Validation only
was requested. No fixes or task closure were authorized.

## Revalidation — 2026-12-31

**Ready with caveats.** All four findings are resolved locally.

- ADJ03-R01 — Unmount cancels queued work. The client checks the initiating
  account after lock acquisition and token retrieval before sending the request.
  Desktop and phone tests covered context changes and exact retry.
- ADJ03-R02 — The reversal receipt invalidates older Auto Adjust previews.
  A synthetic Chromium probe (`node --input-type=module` in web) forced a
  refresh HTTP 503 after version 2 replaced version 1. The old preview and
  confirmation disappeared and preview creation stayed disabled.
- ADJ03-R03 — Changing participant, entry or version clears the reason.
  The same probe switched participants and verified only the new reason was sent.
- ADJ03-R04 — The typed UX-04 fixture supplies canReverse and audit fields.
  The expense picker scenario passed on desktop and phone.

### Checks rerun

- `dotnet test backend/Poker.slnx -c Release --no-restore --filter 'FullyQualifiedName~Adjust|FullyQualifiedName~Reversal|FullyQualifiedName~FinancialCommandTransactionTests|FullyQualifiedName~ApiContractTests'` passed 94/94, zero skipped.
- `npm.cmd --prefix web run test -- --maxWorkers=1` passed 157/157.
- `npm.cmd --prefix web run test:e2e -- adj-03.spec.ts ux-04.spec.ts --workers=1` passed 6/6 with mocked APIs.
- `npm.cmd --prefix web run typecheck` and `npm.cmd --prefix contracts/typescript run check` passed.
- `npm.cmd --prefix web run lint` passed with warnings at ReversalsPanel.tsx:126
  (state update in effect) and ImmediateGame.tsx:118 (Fast Refresh exports).
- `python tools/check_docs.py` and `git diff --check` passed.

AC-ADJ-03 passed locally. TC-ADJ-03 remains partial until integrated T12–T13
with REC-01, stale settlement with SET-05 and reporting with REP-01 at M3.
Hosted CI remains unverified. Task status is unchanged.
