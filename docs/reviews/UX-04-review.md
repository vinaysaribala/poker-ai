# UX-04 — Accessible immediate-game tabs

## 2026-12-27 — Local validation by Codex

### Scope and acceptance

Reviewed the uncommitted UX-04 working tree on `feat/ux-04-game-tabs`
against `866c7b0`. This entry records the earlier local validation.
See the [task card](../roadmap/implementation-backlog.md#ux-04--organize-the-immediate-game-into-accessible-tabs)
and [test matrix](../roadmap/implementation-backlog.md#task-level-unit-integration-and-end-to-end-test-requirements).

- **AC-UX-04 — Partially verified.** The exercised paths passed selection,
  hidden panel behavior, draft and retry preservation, navigation without
  writes, expense refresh and context isolation. Validation message
  retention was not independently verified.
- **TC-UX-04 — Failed.** Both dedicated browser cases passed at 360, 768
  and 1280 CSS pixels, including keyboard focus and overflow checks.
  Six existing smoke cases failed. Same-game fallback when a section
  becomes unavailable is missing.

### Findings at initial review

1. **UX04-R01 · P1 · Open — Financial smoke tests target hidden controls.**
   `web/e2e/exp-01.spec.ts:68` waits for Expense payer and
   `web/e2e/led-01.spec.ts:75` looks for Buy-ins for Alex while Players
   is selected. Both fail on desktop and phone, blocking recovery coverage.
   Select the appropriate tab or narrow-screen section before interaction
   and after context resets or reloads. Retain the financial assertions.
2. **UX04-R02 · P1 · Open — Participant locator is ambiguous.**
   `web/e2e/ux-02.spec.ts:169,186` uses a partial cell name. Playwright
   matched both Alex and the action cell containing Clear host for Alex.
   Strict mode blocks the lifecycle journey on desktop and phone. Match
   the participant name exactly at both assertions.
3. **UX04-R03 · P2 · Open — Unavailable Expenses can leave a blank panel.**
   `web/src/pages/ImmediateGame.tsx:434–436,527–545` selects by context
   and always lists all sections. After a 404,
   `web/src/pages/ExpensesPanel.tsx:128–129,249` can render nothing.
   This code path was identified by inspection. Reflect availability in
   both navigation layouts, fall back to Players with usable focus, and
   test access loss in the same game without discarding pending retries.
4. **UX04-R04 · P2 · Open — Completion evidence is overstated.**
   `docs/progress.md:227,247–252` and
   `docs/roadmap/implementation-backlog.md:258` report local completion.
   The recorded focused run omitted the failing regression cases. Reconcile
   status with the full suite and fallback evidence before claiming completion.

### Validation evidence

- `npm.cmd --prefix web run test` passed 95/95.
- `npm.cmd --prefix web run typecheck` passed.
- `npm.cmd --prefix web run lint` passed with warnings in
  `ReversalsPanel.tsx:104` and `ImmediateGame.tsx:115`.
- In an isolated copy of the working tree, from `web`, after dependency
  installation, `npm.cmd run build` passed with a large-chunk warning.
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` passed 26/32.
  EXP-01, LED-01 and UX-02 each failed on desktop and phone.
- `git diff --check` and `python tools/check_docs.py` passed during validation.
- Hosted CI, physical devices and live financial API behavior were not verified.

### Initial decision

**Not ready.** UX04-R01 through UX04-R04 remain open. Revalidate the
full browser suite and unavailable-section fallback after corrections.
Approval covers recording findings only. No fixes or status changes authorized.

## 2026-12-27 — Approved remediation and local revalidation

The user subsequently approved all four findings: “Fix all four findings before
creating a PR. The first two would cause GitHub CI to fail.”

- **UX04-R01 — Fixed locally.** EXP-01 and LED-01 select the appropriate
  responsive section before interaction and again after reload/context reset.
  Both desktop and phone smoke cases pass.
- **UX04-R02 — Fixed locally.** UX-02 matches participant cells by exact
  accessible name; the desktop and phone lifecycle cases pass.
- **UX04-R03 — Fixed locally.** Expenses reports availability to ImmediateGame.
  A 404 removes it from both navigation layouts, returns selection and focus
  to Players, and leaves the mounted same-game panel and pending retry intact.
  Browser coverage exercises this at 360, 768 and 1280 CSS pixels.
- **UX04-R04 — Fixed locally.** Progress and backlog now record the passing
  local evidence without claiming task completion; the task remains in
  progress pending separate revalidation. UX-04 browser coverage also verifies
  validation-message retention, closing the previously noted evidence gap.

### Verification

- `npm.cmd --prefix web run test` — 96/96 passed.
- `npm.cmd --prefix web run typecheck` — passed.
- `npm.cmd --prefix web run lint` — passed with warnings at
  `ReversalsPanel.tsx:104` and `ImmediateGame.tsx:115`.
- `npm.cmd --prefix web run build` — passed with the nonblocking large-chunk
  advisory.
- `npm.cmd --prefix web run test:e2e -- --workers=4 --reporter=list` — 32/32
  passed across desktop and phone projects.
- `python tools/check_docs.py` — 92 files passed.
- `git diff --check` — passed.

**Current disposition:** All four approved findings are fixed and locally
revalidated. The task remains in progress pending separate revalidation.
Hosted CI and physical-device evidence remain unverified. No PR, commit or push
was created.

## 2026-12-27 — Independent revalidation by Codex

Reviewed the remediated working tree on `feat/ux-04-game-tabs` against
`866c7b0`, including the untracked UX-04 browser test and learning notes.

### Findings and acceptance

- **UX04-R01 closed.** EXP-01 and LED-01 now select the financial section
  after navigation, reload and context changes. The original recovery
  assertions passed on desktop and phone.
- **UX04-R02 closed.** Exact participant cell names disambiguate the
  lifecycle assertions from row actions. Both UX-02 projects passed.
- **UX04-R03 closed.** A same-game expense 404 removes Expenses from both
  layouts, selects Players and focuses the tab or compact selector.
  The hidden retry stays mounted and its stored command survives.
- **UX04-R04 closed.** Progress and backlog now separate local test
  evidence from completion and hosted verification.

**AC-UX-04 passed locally.** The tests verified visible section selection,
draft and validation retention, navigation without writes, retry retention,
expense refresh after reversal and isolation across games, groups and accounts.

**TC-UX-04 passed locally.** Both browser projects exercised 360, 768 and
1280 CSS pixels, captured screenshots and checked page overflow. Keyboard
selection, visible focus, fallback and existing financial regressions passed.

### Validation

- `npm.cmd --prefix web run test` initially had 10 failures including
  timeouts while the isolated copy was installing dependencies. The cause
  was not established. `npm.cmd --prefix web run test -- --maxWorkers=2`
  and the unchanged default command run alone both passed 96/96.
- `npm.cmd --prefix web run typecheck` and `npm.cmd --prefix web run lint`
  passed with the previously noted lint warnings.
- In an isolated copy of the working tree, from `web`, ran
  `npm.cmd ci --prefer-offline --no-audit --no-fund`, then
  `npm.cmd run build` (passed with chunk-size advisory) and
  `npm.cmd run test:e2e -- --workers=4 --reporter=list` (32/32 passed).
- `git diff --check` passed. Browser scenarios used synthetic responses.
  Hosted CI, physical devices and live API behavior were not verified.

**Ready for PR.** No open review findings. This revalidation changes only
the review record and does not mark UX-04 complete.
