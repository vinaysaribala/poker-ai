# FND-04 independent review

## 2026-12-17 — Codex

### Scope

Reviewed the working tree against `fb34325`, including untracked workflow,
fixture, checker, tests, runbook and learning notes, tracked documentation
changes and the existing quality workflow. FND-01 and FND-03 are complete.
FND-04 remains in progress. Hosted execution and provisioning were excluded.

### Acceptance

- **AC-FND-04 — Passed for the current workflow.** The PR and main jobs run
  reviewable plan-only steps with read-only contents, no persisted checkout
  credentials, no cloud login, no OIDC grant and no apply or destroy step.
- **TC-FND-04 — Passed** for local Terraform validation and scanner design
  review. The runbook covers policy scope, finding disposition and future
  scanner pinning at AZ-02.
- **Backlog test matrix — Failed** for automated policy regression checks
  below. Environment isolation, encrypted locked state, approval, drift and
  disposable-environment cleanup walkthroughs passed document review.
- **Not verified** — hosted Actions execution and external protections.
  The existing card cites NFR-06 (performance). The traceability map at
  line 125 assigns FND-04 to NFR-07 (portability), used for this review.

### Findings

**FND04-R01 · P2 · Open — Docker commands can escape the plan-only check**

At `tools/check_iac.py:19`, the literal search assumes the word Terraform
immediately precedes the operation. Appending a Docker step using the
workflow mount, `-w /workspace/infra/terraform hashicorp/terraform:1.13.5`
and either `apply` or `destroy` returned no errors. The current
`-chdir=infra/terraform` form was caught because the path ends in terraform.
An ordinary working-directory change can therefore leave a forbidden step
green. Restrict executable steps to the approved command sequence and test
both Docker forms with the real workflow as the baseline.

**FND04-R02 · P2 · Open — Extra Terraform configuration goes unchecked**

At `tools/check_iac.py:36`, only `versions.tf` is inspected. Adding
`main.tf` with `provider "azurerm" {}` alongside the unchanged fixture
returned no errors. CI could initialize an unintended provider before any
later validation failure. For this fixed fixture, reject additional root
`.tf` and `.tf.json` files and check the complete allowed configuration.
Cover extra files and appended blocks in regression tests.

### Validation

- `git diff --check` and `python tools/check_iac.py` passed.
- `python -m unittest discover -s tools/tests -p "test_*.py"` passed 16 tests.
- Ran the four Docker commands in `docs/quality-gates.md` verbatim with
  `hashicorp/terraform:1.13.5`. Format, backend-disabled init, validate and
  plan passed. Plan reported no changes.
- `python -` with temporary files and mocked workflow reads reproduced both
  findings. Removing the validate command was correctly rejected.
  No synthetic Terraform command was executed.

### Decision

**Not ready.** Both policy checks accepted prohibited changes. Retest both
findings and capture hosted evidence separately. Review only was authorized.
No corrections, publishing, provisioning or closure approved.

## 2026-12-17 — Revalidation by Codex

### Scope and acceptance

Retested the revised working tree against `fb34325`. AC-FND-04 passed for
the current read-only workflow. TC-FND-04 passed locally for Terraform and
the previously reviewed scan design. Environment, state and cleanup review
still passes. Automated policy regression checks failed. Hosted Actions
and external protections remain unverified.

### Findings and follow-up

- **FND04-R01 · P2 · Open, partially corrected.** Both single-line Docker
  forms now reject apply and destroy. At `tools/check_iac.py:39` the step
  matcher skips YAML list entries beginning with `- run: |`. The fallback
  pattern at line 48 cannot match across lines. Appending such a step with
  the actual Docker plan prefix through the working directory argument,
  a shell line continuation and either operation on the next line returned
  no errors. This lets an unapproved command pass the check. Validate the
  complete workflow against a fixed template or inspect parsed steps and
  reject unapproved forms. Test both multiline operations as text only.
- **FND04-R03 · P2 · Open.** At `tools/check_iac.py:40–43`, membership
  and count allow duplicate approved steps. Replacing plan with a second
  validate returned no errors, leaving CI without a reviewable plan.
  Compare the ordered sequence against the approved tuple and test
  replacement, omission and reordering.
- **FND04-R02 · Resolved.** Extra root `main.tf`, `main.tf.json` and a
  provider appended to `versions.tf` were each rejected independently.

### Validation

- `git diff --check` and `python tools/check_iac.py` passed.
- `python -m unittest discover -s tools/tests -p "test_*.py"` passed 19 tests.
- Reran all four Docker commands from `docs/quality-gates.md` with Terraform
  1.13.5. Format, init, validate and plan each exited zero. No changes planned.
- `python -` with temporary fixtures and mocked reads of the actual workflow
  produced the results above. No modified workflow was executed.

### Decision

**Not ready.** Retest R01 and R03 after correction. This request authorized
revalidation only. No implementation changes or task closure approved.

## 2026-12-17 — Second revalidation by Codex

### Scope and acceptance

Reviewed the revised checker and tests against the working tree at baseline
`fb34325`. AC-FND-04 passed for the current read-only plan workflow.
TC-FND-04 and the local policy checks passed. The prior scanner design,
environment, state and cleanup walkthrough results still apply.

### Findings and follow-up

- **FND04-R01 resolved.** Full workflow comparison rejected all eight
  combinations of apply or destroy, either Docker working-directory form
  and single-line or continued commands.
- **FND04-R02 remains resolved.** Extra root Terraform and JSON files and
  an appended provider were rejected independently.
- **FND04-R03 resolved.** Replacing plan with validate, omitting plan and
  swapping validate and plan were all rejected. The third case in
  `tools/tests/test_check_iac.py:74` inserts a duplicate. A separate
  in-memory swap verified actual reordering.

### Validation

- `git diff --check` and `python tools/check_iac.py` passed.
- `python -m unittest discover -s tools/tests -p "test_*.py"` passed 22 tests.
- `python -` using temporary copies of the real workflow and fixture passed
  the unchanged control and all 14 negative cases. No altered commands ran.
- Reran the four Docker commands in `docs/quality-gates.md` verbatim.
  Terraform 1.13.5 format, init, validate and plan exited zero with no
  planned changes.

### Decision

**Ready with caveats.** No open findings. Hosted GitHub Actions execution
and external protections remain unverified. Only revalidation was authorized.
Task status is unchanged.
