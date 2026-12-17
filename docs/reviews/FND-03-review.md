# FND-03 — Automated repository quality gates

## 2026-12-17 — Initial independent review

Codex reviewed the working tree against `90def90`, including the untracked
workflow, Python checker, tests, quality guide and learning notes. Assistant
workflow setup was separate from the FND-03 deliverables. This entry captures
the original review before the review-record workflow was added.

### Acceptance

See the [task card and test matrix](../roadmap/implementation-backlog.md),
[quality guide](../quality-gates.md) and [progress](../progress.md).

| Requirement | Result | Evidence |
|---|---|---|
| AC-FND-03 local and CI command parity | Passed | All three commands matched after normalizing the Python executable name. |
| AC-FND-03 failures prevent merge | Failed | GitHub reported unprotected main and no effective branch rules. |
| TC-FND-03 local negative check | Passed | An in-memory missing link produced exit code 1. |
| TC-FND-03 workflow syntax and hosted intentional failure | Not verified | Commands inspected. No independent YAML parser or hosted run evidence available. |
| TC-FND-03 simulated blocked merge and recovery | Not verified | No test PR evidence. |

### Findings

#### FND03-R01 — P1 High — Open — Required check missing

`docs/quality-gates.md:38–49`, `docs/progress.md:45–50`. The guide describes
required protection, but GitHub reported no applicable enforcement. A failing
check could still permit a merge. With separate authorization for each GitHub
operation, publish the workflow, require its exact check on main, and demonstrate
a broken-link PR blocked for a user without bypass privileges. Repair the link
and record the passing run and merge eligibility. Never merge the broken change.

#### FND03-R02 — P2 Medium — Open — Inline examples trigger false failures

`tools/check_docs.py:37–40`. The checker reported a missing destination for
the literal example below, which could block valid documentation.

```markdown
Use `[example](absent.md)` to demonstrate Markdown syntax.
```

Skip inline code spans while checking real links on the same line. Add tests in
`tools/tests/test_check_docs.py` for multiple spans, different backtick lengths,
mixed examples and real links, and preservation of fenced-code behavior.

#### FND03-R03 — P2 Medium — Open — Link validity depends on host files

`tools/check_docs.py:48–51`. From the root README, the checker accepted
`../poker-ai/README.md` because the checkout directory was named `poker-ai`.
This path leaves and re-enters the checkout. Existence alone also permits
targets available only on a developer machine, so CI can disagree.

Validate paths against repository boundaries, preserve legitimate parent
references within the repository and document how ignored and untracked targets
are handled. Test escaping paths, checkout-name dependence and valid sibling links.

#### FND03-R04 — P3 Low — Open — Caching trade-offs omitted

`docs/learning/FND-03-foundation-notes.md:27–32` omits the learning objective
in `docs/roadmap/implementation-backlog.md:55`. Explain hits, misses, lockfile
invalidation, stale and untrusted entries, why the current checks need no cache
and when future .NET and React projects should evaluate one.

### Validation evidence

| Command or inspection | Observed result |
|---|---|
| `python -m unittest discover -s tools/tests -p "test_*.py"` | 4 tests passed with Python 3.15.2 |
| `python tools/check_docs.py` | 48 Markdown files passed at initial review |
| `docker compose --env-file .env.example config --quiet` | Exit 0 with a local Docker configuration access warning |
| `git diff --check` | Passed for tracked changes |
| GitHub CLI branch and effective rules queries | Protected flag false, no applicable rules returned |
| `gh run list --workflow quality.yml --limit 3 --json conclusion,event` | HTTP 404 for workflow on the default branch |

The workflow pins checkout by SHA, disables credential persistence and grants
read-only contents access. The SHA-to-release mapping was not independently
verified. No API or web project existed to build or type-check.

### Decision

**Not ready.** All four findings remain open. Hosted CI and merge-block evidence
are outstanding. No fixes, GitHub operations or task completion were approved
by this review. No revalidation has been recorded.

## 2026-12-17 — Revalidation of approved fixes

**Scope:** Revalidated the approved R01–R04 corrections from `a9dc3ed` through
`12f9f43`. This is a follow-up to the original review, not a replacement for it.
**Reviewer:** Copilot revalidation using focused tests and hosted GitHub evidence;
no separate independent code review was run for this follow-up.

### Acceptance

| Requirement | Result | Evidence |
|---|---|---|
| AC-FND-03 local checks are mirrored by CI | Passed | All three local commands passed; the final hosted `Repository quality` run passed. |
| AC-FND-03 failures block merge | Passed | Active ruleset `29835112` requires `Repository quality` on `main`, uses strict status checks, and has no bypass actors. |
| TC-FND-03 intentional failure and recovery | Passed | Run `50124875290` failed on the deliberate missing target at `1414667`; PR #1 was `BLOCKED`. Repaired-link run `50125037684` passed and the PR became `CLEAN`. |
| Final PR tree passes CI | Passed | Run `50125628979` passed on final-tree revision `12f9f43`; the temporary probe was removed. PR #1 remains open and unmerged. |

### Finding status

| Finding | Status | Retest evidence |
|---|---|---|
| FND03-R01 — Required check missing | Resolved | Active strict ruleset; deliberate failure blocked PR #1; repaired check passed. |
| FND03-R02 — Inline examples trigger false failures | Resolved | 11 checker tests pass, including inline spans, mismatched backtick lengths and mixed example/real links. |
| FND03-R03 — Link validity depends on host files | Resolved | Tests cover repository-boundary escapes and in-repository parent/sibling targets; checker uses tracked and unignored untracked inventory. |
| FND03-R04 — Caching trade-offs omitted | Resolved | FND-03 learning notes now cover hits/misses, invalidation, stale/untrusted entries, and when caching is appropriate. |

### Validation

| Command or inspection | Result |
|---|---|
| `python -m unittest discover -s tools/tests -p "test_*.py"` | 11 tests passed. |
| `python tools/check_docs.py` | 50 Markdown files passed. |
| `docker compose --env-file .env.example config --quiet` | Passed. |
| `git diff --check` | Passed. |
| GitHub Actions run `50125628979` at `12f9f43` | `Repository quality` passed, including checker tests, documentation and Compose validation. |
| PR #1 status | `CLEAN`; not merged. |

The hosted run emitted a non-blocking GitHub Actions Node.js 20 deprecation
notice for the pinned checkout action. It did not affect the successful check.

### Decision

**Ready for merge; not merged.** AC-FND-03, TC-FND-03 and all four approved
findings are verified. No subsequent task is authorized by this revalidation.

## 2026-12-17 — Independent Codex revalidation

Reviewed FND-03 from `90def90` through PR #1 head `c431924`. Local checks included
the working tree. Uncommitted assistant workflow edits were outside the task scope.

| Finding | Result | Evidence |
|---|---|---|
| FND03-R01 | Resolved | Active ruleset 29835112 requires strict Repository quality checks on main with no bypass actors. |
| FND03-R02 | Resolved | Inline examples were skipped while a missing real link on the same line was reported. |
| FND03-R03 | Resolved | Checkout escape and re-entry rejected, valid internal parent link accepted, ignored and untracked inventory tests passed. |
| FND03-R04 | Resolved | Learning notes lines 36–51 explain cache costs, invalidation, trust and future adoption. |

AC-FND-03 and TC-FND-03 passed for the PR. GitHub CLI confirmed the deliberate
documentation failure in run 50124875290 and passing runs 50125037684,
50125628979 and 50127197300. The earlier reviewer recorded the historical
blocked state. PR #1 was open and CLEAN at this check.

The three [documented commands](../quality-gates.md) passed locally with 11
unit tests, 50 Markdown files and Compose exit 0 despite a local Docker config
access warning. `git diff --check 90def90` passed.

### FND03-R05 — P2 Medium — Open — Unstaged asset deletion passes locally

`tools/check_docs.py:91,148–149,159`. In a temporary Git repository, adding
README.md and its linked logo.png to the index and then deleting the image from
disk yielded no errors. Staging the deletion yielded a missing-target error.
The cached inventory still contains the deleted path, so a developer checking
before staging can see a false pass. Require an existing target as well as
inventory membership and add a regression covering both deletion states.

**Ready with caveats.** The required hosted gate works. R05 affects local feedback
before staging. No correction, merge or subsequent task was authorized here.

## 2026-12-17 — FND03-R05 revalidation

**Scope:** Fixed only the R05 stale-inventory behavior in the Markdown link
checker. The checker now requires the resolved target to exist on disk as well as
to belong to the tracked/unignored repository inventory. Existing repository
boundary checks are unchanged.

### Finding status

| Finding | Result | Evidence |
|---|---|---|
| FND03-R05 — Unstaged asset deletion passes locally | Resolved | New regression tests confirm both an unstaged deleted asset still listed in Git's cached inventory and a staged asset deletion are reported as missing link targets. |
| Existing repository boundary protections | Preserved | The existing path escape, host-only file, and valid in-repository parent/sibling regression tests continue to pass. |

### Validation

| Command | Result |
|---|---|
| `python -m unittest discover -s tools/tests -p "test_*.py"` | 13 tests passed, including both deletion regressions. |
| `python tools/check_docs.py` | 50 Markdown files passed. |
| `docker compose --env-file .env.example config --quiet` | Passed. |
| `git diff --check` | Passed. |

**Decision:** R05 is resolved. No commit, push, merge, or FND-04 work was done.

## 2026-12-17 — Independent Codex revalidation of FND03-R05

**Resolved locally.** Reviewed the checker and two new tests against `c431924`.
In a separate temporary Git repository, the checker returned 0 with the linked
image present, 1 after deletion, 1 after staging the deletion and 0 after
restoring the image. R01–R04 remain resolved. No new findings.

All three [local quality commands](../quality-gates.md) passed with 13 tests,
50 Markdown files and Compose exit 0 despite a Docker configuration access
warning. `git diff --check` passed.

**Ready with caveats.** Prior AC-FND-03 and TC-FND-03 evidence stands. GitHub
confirmed strict ruleset 29835112 remains active without bypass actors. PR #1
was open and CLEAN with successful run 50127197300 at `c431924`. That revision
excludes the uncommitted R05 fix and tests. Hosted validation of the updated
revision is pending. No publication, merge or task change was authorized.
