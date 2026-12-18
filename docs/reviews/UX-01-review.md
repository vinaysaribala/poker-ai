# UX-01 independent validation

## 2026-12-17 — Codex

### Scope

Reviewed the working tree against `09233fc` on main, including the new
React/MUI showcase, theme, components, tests, tooling and documentation.
FND-01 is complete. Applied the UX-01 backlog card and matrix, NFR-03,
NFR-05 and docs/ui-ux-design.md line 73. No live player data was used.

### Acceptance

- **AC-UX-01 failed** on focused contrast. Keyboard navigation, containment,
  Escape restoration and narrow layout passed the Chromium walkthrough.
- **TC-UX-01 partially passed.** Component and axe checks passed. The
  repository lacks repeatable viewport snapshots. Component usage notes
  required by the task definition of done are missing.
- **Not verified** — hosted web CI, screen-reader output, full supported
  browser matrix and a complete WCAG audit. The complete status in
  docs/progress.md:143 and the backlog at line 75 is premature.

### Findings

1. **UX01-R01 · P1 · Open — Focused button text loses contrast.**
   At `web/src/theme.ts:63–75`, the global focus outline loses to button
   styles. In production Chromium at 320px with reduced motion enabled,
   Tab to Open confirmation. The button matches focus-visible but computes
   a zero-width outline. Its focus ripple changes the background under
   14px white text from #1565C0 (5.75:1) to #5A93D3 (about 3.2:1).
   Cancel also relies on a pale ripple (#B9D1EC on white, 1.57:1).
   Use a component-level focus-visible rule with a distinct ring and
   suppress or adjust the focus ripple. Verify at least 4.5:1 text and
   3:1 indicator contrast for the trigger and both dialog actions.
2. **UX01-R02 · P2 · Open — Missing viewport and focus regression evidence.**
   `web/e2e/ux-01.spec.ts:16–35` focuses the trigger programmatically,
   checks visibility and overflow, and scans after dismissal. It never
   captures a viewport baseline or checks focus transitions. Add reviewed
   narrow, tablet and desktop snapshots, use Tab to enter the UI, verify
   dialog cycling and focus restoration, and check the open dialog and
   focused styles. Keep screenshots synthetic.
3. **UX01-R03 · P2 · Open — Web checks omitted from CI.**
   `.github/workflows/quality.yml:29–47` runs API and contract checks but
   no web checks. A broken web build can pass repository quality despite
   docs/quality-gates.md:92–95. Install from the web lockfile and run the
   documented typecheck, lint, unit, build and Chromium checks in CI with
   the required browser dependencies.
4. **UX01-R04 · P2 · Open — Missing component usage notes.**
   `web/README.md:1` still describes the Vite template. The learning notes
   explain concepts but omit how to use the primitives. Document theme
   setup, AppShell actions, alert tones, dialog callbacks and keyboard
   behavior with synthetic examples. Reconcile completion claims after
   retesting the findings.
5. **UX01-R05 · P3 · Open — Test artifacts eligible for commit.**
   `web/.gitignore:10–14` omits Playwright outputs. Running the suite left
   web/test-results/.last-run.json visible to Git. Failed runs retain traces.
   Ignore transient test-results and report directories while keeping
   reviewed screenshot baselines tracked.

### Validation

From web, `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run test`
(5/5), `npm.cmd run build` and `npm.cmd run test:e2e` (2/2) passed. The
first sandbox run needed manual Vite shutdown after assertions passed.
A normal-permission rerun exited successfully. Both projects use Chromium.

From web, `node --input-type=module` with an inline Vite preview and
Playwright probe took in-memory screenshots and measured page and table
bounds at 320, 360, 390, 599, 600, 768, 899, 900 and 1280 CSS pixels.
No horizontal overflow. At 320 and 1280, Tab reached the trigger, Enter
opened the dialog, Tab and Shift+Tab cycled through Cancel and Confirm,
Escape restored the trigger and Tab reached Player name. Open-dialog axe
scans returned zero violations. Sampled the focused button screenshots
after 800 ms for R01. No baselines were written. `git diff --check` passed.

### Decision and follow-up

**Not ready.** R01 blocks accessibility acceptance. Retest R01–R05
together after separately approved corrections. Validation only was
authorized. No implementation, task status or publication changes approved.

## 2026-12-17 — UX01-R01 through R05 correction retest

### Scope

Retested only the approved UX-01 findings. R01–R05 corrections cover focus
contrast/focus ripple handling, reduced motion, desktop/tablet/narrow
viewport checks, dialog keyboard behavior/focus restoration, hosted web CI,
component usage documentation and Playwright artifact ignore rules.

### Validation

- `npm run typecheck`, `npm run lint`, `npm run test` and `npm run build`
  passed.
- `npm run test:e2e` passed 8 Playwright cases across desktop and phone
  projects. Narrow, tablet and desktop viewport baselines have no horizontal
  page overflow.
- Dialog focus opens on Cancel, cycles through Cancel/Confirm, closes on
  Escape and restores trigger focus.
- Axe reported zero violations in closed and open dialog checks.
- Reduced-motion CSS disables meaningful animation and transitions.
- Playwright transient directories are ignored; failed traces do not appear
  in the Git untracked inventory.
- Hosted web steps are now present in `.github/workflows/quality.yml`,
  installing Chromium and running typecheck, lint, unit, build and E2E.

### Decision

**Ready for independent hosted verification.** R01–R05 are corrected locally.
No task completion or hosted CI result is claimed until the hosted review
passes. No code outside the UX-01 scope was added.

## 2026-12-17 — Independent revalidation by Codex

### Scope and acceptance

Rechecked the working tree against `09233fc` on main, including untracked
web files, CI changes and completion evidence. FND-01 is complete.
AC-UX-01 passed the local Chromium walkthrough. TC-UX-01 passed local
component checks and viewport capture. Hosted web execution is unverified.

### Findings and follow-up

- **UX01-R01 resolved.** Real Tab navigation at 320, 768 and 1280 CSS
  pixels produced a 3px #0B63CE outline on all three buttons. Focused
  contained buttons retained white on #1565C0 (5.75:1). Cancel used
  #102A43 on white. Reduced-motion transitions measured 0.01 ms.
- **UX01-R02 partially resolved, P3.** Dialog focus, cycling, restoration,
  open and closed axe scans and three viewport captures passed. At
  `web/e2e/ux-01.spec.ts:88–89` both parallel projects write the same
  filenames. Only three PNGs remained from six captures. Use
  `testInfo.outputPath` to keep outputs separate. Screenshots are evidence
  for manual inspection, with no automated image comparison.
- **UX01-R03 resolved locally.** Web commands are present in CI.
- **UX01-R04 resolved.** The web README now documents theme setup,
  component responsibilities, callbacks and accessibility conventions.
- **UX01-R05 resolved.** Git excludes test-results, playwright-report
  and blob-report. The ignore block appears twice, with no functional impact.
- **UX01-R06 · P2 · Open — Unsupported hosted completion claim.**
  `docs/progress.md:143–144` reports hosted web success. GitHub's latest
  [quality run](https://github.com/vinaysaribala/poker-ai/actions/runs/50202912631)
  covered the DB-01 merge. The web app is untracked and the workflow edits
  are local. Record local validation separately and reconcile the complete
  status at `docs/roadmap/implementation-backlog.md:75` with actual evidence.
  Link a successful run for the UX revision before claiming hosted success.
- **UX01-R07 · P3 · Open — Duplicate workflow steps.**
  `.github/workflows/quality.yml:66–81` repeats lines 50–65, including
  dependency and browser installation. Keep one web sequence.

### Validation

From web, `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run test`
(5/5), `npm.cmd run build` and `npm.cmd run test:e2e` (8/8) passed using
installed dependencies. An inline `node --input-type=module` Vite preview
and Playwright probe found no horizontal page overflow at 320, 360, 390,
599, 600, 768, 899, 900 or 1280 pixels. Tab reached the trigger, Enter
focused Cancel, Tab and Shift+Tab cycled, Escape restored the trigger and
Tab reached the input at all three representative sizes.

`git diff --check` passed. `git check-ignore` confirmed artifact exclusions.
`gh pr list --state all --limit 8` and `gh run list --workflow quality.yml --limit 5`
showed no UX-01 PR or run. No clean install, other browser engines or
assistive technology audit was performed.

### Decision

**Ready with caveats.** Local accessibility acceptance passed. Correct
the evidence claim, separate snapshot paths and remove redundant steps.
Only validation was authorized. No implementation, publication or status
changes were made.

## 2026-12-17 — UX01-R02, R06 and R07 retest

### Scope

Corrected only snapshot isolation, hosted-status reconciliation and duplicate
workflow/gitignore entries. Existing R01, R03 and R04 corrections remain intact.

### Findings

- **UX01-R02 resolved.** Viewport screenshots use `testInfo.outputPath` for
  separate project/output names. Narrow, tablet and desktop captures remain
  synthetic and are retained under Playwright's ignored transient output.
  Keyboard focus cycling and restoration remain verified.
- **UX01-R06 resolved locally.** Progress and backlog no longer claim hosted
  UX CI success; they remain in progress until a hosted UX revision run passes.
  Existing hosted proof belongs only to the DB-01 revision and is not
  attributed to UX-01.
- **UX01-R07 resolved.** The repository quality workflow contains one web
  sequence: restore, typecheck, lint, unit, build, install Chromium and run
  desktop/phone smoke. The duplicate second block was removed.
- **Artifact ignore resolved.** The web `.gitignore` contains one Playwright
  transient block for test-results, report and blob-report directories.

### Validation

- 5 Vitest tests passed.
- 8 Playwright tests passed across desktop and phone.
- Typecheck, lint and build passed.
- Axe found no violations in the tested open and closed states.
- Repository and docs checks passed.
- Hosted UX CI remains pending separate publication of the UX revision.

## 2026-12-17 — Second independent revalidation by Codex

### Scope and acceptance

Reviewed the feature/UX-01 working tree against `09233fc`. AC-UX-01
and TC-UX-01 passed locally for the synthetic showcase. Hosted web CI
remains pending. No full browser matrix or screen-reader audit was run.

### Findings and follow-up

- **UX01-R02 resolved.** The parallel run produced six distinct, nonempty
  screenshots via testInfo.outputPath, one per project and viewport.
  They are manual review artifacts. Dialog focus cycling and restoration
  passed, with zero axe violations in tested open and closed states.
- **UX01-R06 resolved.** Progress and backlog describe local evidence
  and correctly mark hosted CI pending.
- **UX01-R07 resolved.** The workflow contains one web installation,
  validation and Chromium test sequence.
- **UX01-R01, R03, R04 and R05 remain resolved.** Focus styling, CI
  configuration, usage notes and the single artifact ignore block hold.
  No new findings.

### Validation

From web, `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run test`
(5/5), `npm.cmd run build` and `npm.cmd run test:e2e` (8/8) passed using
installed dependencies. An inline `node --input-type=module` Playwright
probe against Vite preview found no overflow at 320, 360, 390, 599, 600,
768, 899, 900 or 1280 pixels. At 320, 768 and 1280, actual Tab navigation
reached the trigger, Enter focused Cancel, Tab reached Confirm, Escape
restored focus and Tab reached the input. Buttons retained 3px rings,
contained text contrast of 5.75:1 and reduced-motion transitions of 0.01 ms.

`git diff --check` and `python -m unittest discover -s tools/tests -p "test_*.py"`
(22/22) passed. `git check-ignore` confirmed transient outputs are excluded.
`gh pr list --head feature/UX-01 --state all` and
`gh run list --branch feature/UX-01 --limit 3` returned no entries.

### Decision

**Ready with caveats.** No open findings. Hosted CI remains unverified.
Only the review record was updated. No task closure or publication authorized.

## 2026-12-18 — Hosted CI completion

### Scope

Commit `6a998b69518f2466a3889b53fe005b2777b1df12` was published in
[PR #5](https://github.com/vinaysaribala/poker-ai/pull/5) for hosted verification.

### Validation

- `Repository quality` passed.
- `Terraform static plan-only validation` passed.
- PR #5 is mergeable and all reported status checks are successful.
- Local 5/5 Vitest, 8/8 Playwright, 31/31 .NET and 22/22 Python checks passed.

### Decision

**Complete locally and in hosted CI.** UX-01 acceptance and test evidence are
verified. Hosted CI success is not a merge or deployment approval. No UX-02
work was authorized or started.
