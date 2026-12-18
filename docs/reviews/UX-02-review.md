# UX-02 validation

## 2026-12-18 · Codex

### Scope

Working tree against 6d79c8c, including untracked pages and browser tests.
UX-01 is complete. Reviewed the responsive shell, synthetic flow and states
against the [task card](../roadmap/implementation-backlog.md#ux-02--build-responsive-application-shell-and-prototype),
FR-03, FR-04 and NFR-05. Server authorization and persistence are outside scope.

### Acceptance

- AC-UX-02 failed for the immediate-game interaction. Explicit loading,
  empty and error examples passed on the states route.
- TC-UX-02 passed for responsive smoke at 320, 768 and 1280 pixels and
  keyboard dialog behavior. End-to-end keyboard navigation through group
  selection and participant entry remains unverified.

### Findings

- **UX02-R01 · P2 · Fixed** — `web/src/pages/ImmediateGame.tsx:53` and
  line 69. Entering Casey and clicking Add synthetic participant replaces
  the input with Taylor. The roster still contains only Alex, Sam and Jordan.
  Append the entered name to an in-memory roster and test the resulting row.
- **UX02-R02 · P2 · Fixed** — `web/src/pages/ImmediateGame.tsx:30`.
  Enter Casey under Friday Night and select Family Table. The heading changes
  while Casey remains in the input. Reset or isolate draft state by group
  and test switching with an active draft. Only synthetic data was involved.
- **UX02-R03 · P2 · Fixed** — `web/src/pages/ImmediateGame.tsx:86-87`.
  Confirm and Cancel both dismiss the dialog with no observable difference.
  Show a local simulated success state only on confirmation and test both
  outcomes without creating a real game.

### Validation

After the approved fixes, local recheck passed:

- `npm.cmd run lint`
- `npm.cmd run typecheck`
- `npm.cmd run test` (8/8)
- `npm.cmd run build`
- `npm.cmd run test:e2e` (8/8)

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(5/5), `npm.cmd run build` (chunk size warning) and `npm.cmd run test:e2e`
(8/8 including axe scans) passed. A separate `node --input-type=module`
probe using Vite and Playwright Chromium at 320×720 reproduced R01–R03.
`git diff --check` passed. Hosted CI and physical devices were not verified.

### Decision

**Not ready.** The local completion claim needs the three interactions
above resolved and retested. Validation only, no fixes or closure approved.

## 2026-12-18 · Codex revalidation

### Scope and acceptance

Retested the corrected UX-02 working tree against baseline `6d79c8c`.
**AC-UX-02 passed** for the responsive synthetic flow and explicit loading,
empty and error examples. **TC-UX-02 passed** for responsive browser smoke
and keyboard navigation. UX-01 is complete.

### Follow-up findings

- **UX02-R01 · P2 · Verified fixed.** Entering Casey and activating Add
  produced a Casey roster cell (`web/src/pages/ImmediateGame.tsx:34–46`).
- **UX02-R02 · P2 · Verified fixed.** Switching from Friday Night to Family
  Table cleared the Drew draft and removed Casey from the displayed roster
  (`web/src/App.tsx:36`).
- **UX02-R03 · P2 · Verified fixed.** Escape showed “Opening cancelled”.
  Confirm replaced it with “Synthetic game opened” in local prototype state
  (`web/src/pages/ImmediateGame.tsx:49–72`). Component tests also cover Cancel.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(8/8), `npm.cmd run build` (nonblocking chunk warning above 500 kB) and
`npm.cmd run test:e2e` (8/8 including axe scans) passed.
An independent `node --input-type=module` Vite and Playwright Chromium probe
completed all three scenarios using only the keyboard at 320, 768 and 1280 px.
Final document widths matched each viewport. `git diff --check` passed.
Hosted CI and physical devices were not verified.

### Decision

**Ready.** All three findings are resolved locally. This revalidation
supersedes the earlier decision. No task closure or implementation edits
were authorized or performed during revalidation.

## 2026-12-18 · Completion

### Criterion disposition

- **AC-UX-02:** Verified locally for responsive 320, 768 and 1280 pixel
  widths and explicit loading, empty and error states.
- **TC-UX-02:** Verified locally with 8/8 Playwright checks across desktop
  and phone projects, 8/8 Vitest checks, axe scans and keyboard navigation.
- **Prerequisite:** UX-01 is complete.
- **Findings:** UX02-R01, UX02-R02 and UX02-R03 are verified fixed.

### Final validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(8/8), `npm.cmd run build` and `npm.cmd run test:e2e` (8/8) passed.
The build reports only a nonblocking bundle-size warning above 500 kB.
`git diff --check` passed.

### Decision

**Complete locally.** Hosted CI and physical-device evidence remain outstanding
and are not represented as passed. No commit, push, deployment or hosted resource
operation was performed.

## 2026-12-18 · Codex revalidation of commit 602f691

### Scope and acceptance

Retested UX-02 on a clean checkout at `602f691` against parent `6d79c8c`.
UX-01 is complete. **AC-UX-02 passed** for responsive game interaction and
explicit loading, empty and error examples. **TC-UX-02 passed** for browser
smoke and keyboard navigation.

### Findings and follow-up

No new findings. All three P2 findings remain **verified fixed**.

- UX02-R01 — Adding Casey produced the expected participant row.
- UX02-R02 — Switching to Family Table cleared the draft Drew and the Casey row.
- UX02-R03 — Cancelling and confirming produced distinct outcomes. Confirmation
  replaced the cancellation message.

### Validation

From `web/`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(8/8), `npm.cmd run build` and `npm.cmd run test:e2e` (8/8 including axe)
passed. Vite reported a nonblocking chunk-size warning above 500 kB.
An independent `node --input-type=module` probe using Vite preview and
Playwright Chromium verified all three fixes with keyboard input alone on
the production build at 320, 768 and 1280 px. Final document widths matched
the viewports. `git diff --check 6d79c8c HEAD` passed.

### Decision

**Ready locally.** Hosted CI and physical devices were not verified.
Revalidation only. No implementation or task status changes were authorized.
