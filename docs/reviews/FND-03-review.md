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
