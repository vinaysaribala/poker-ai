# AUTH-06 independent design review

## 2026-12-29 — Codex

**Scope.** Reviewed the working tree on `docs/auth-06-design-review` against
`main` at `ea41fa5`. Includes the draft, learning notes, backlog and progress
changes. AUTH-02 and GRP-01 provide the local baseline. AUTH-03 is migration
evidence. No runtime implementation or provider verification was in scope.

### Findings

1. **AUTH06-R01 · P1 · Open — First-time claimant has no defined entry path.**
   [Design lines 20–22](../auth-06-account-access-design.md#L20) require an
   authorized group context before proof. Lines 69–70 assume A and B can
   request profiles before joining. Neither case explains how a new account
   with no groups reaches that context while line 32 protects group existence.
   The current membership list cannot supply it. Specify a nonmember entry
   path, what the user can see before approval and how proof binds to the
   intended group. Walk through a first login with no memberships and
   matching profiles in two groups, with independent owner decisions.
2. **AUTH06-R02 · P2 · Open — Ambiguous matches stop before resolution.**
   [Design lines 21–24 and 73](../auth-06-account-access-design.md#L21)
   route conflicts to manual review but do not define how the owner resolves
   them. One verified number shared by two unlinked profiles also has no
   explicit outcome. Define how to resolve or decline both kinds of ambiguity,
   bind the selected profile to current proof and recheck before linking.
   Include an account already linked elsewhere in that group. The existing
   [approval guard](../../backend/src/Poker.Infrastructure/Persistence/InvitationStore.cs#L237)
   rejects a second link. Verify no duplicate link or silent reassignment.
3. **AUTH06-R03 · P2 · Open — Self-entry requirements conflict.**
   [Design line 7](../auth-06-account-access-design.md#L7) cites FR-22 as
   governing, but [FR-22 line 29](../requirements.md#L29) still requires
   configurable self-entry or approval requests. D148 and the matrix deny
   both for Players. Explicitly reconcile FR-22 with D148 while preserving
   membership invitation rules. Verify both legacy modes produce denied writes.

### Acceptance and validation

- **AC-AUTH-06 — Failed.** Matrix coverage passed for all D148 sections,
  roles, REST, UI and realtime. Migration and regression follow-ups are
  recorded. The end-to-end flow remains incomplete under R01 and R02.
- **TC-AUTH-06 — Failed at design review.** The walkthrough covers the named
  cases, including rejection, contact changes, concurrent decisions, preserved
  history, denied writes, isolation and live revocation. First access and
  conflict resolution cannot be traced through to a decision.
- **Passed.** `git diff main --check` for tracked edits and
  `python tools/check_docs.py` for 98 documents before the review record.
  Inspected both untracked drafts separately and compared current invitation,
  game read and Player entry policies. No application tests were run.
- **Not verified.** Runtime enforcement, migration, provider proof, SMS costs
  and live delivery remain outside this design review.

**Decision — Not ready.** Keep AUTH-04 paused. Corrections are not authorized
by this review. Revalidate R01–R03 after approved edits.

## 2026-12-29 — Copilot author-side recheck

**Scope and independence.** Rechecked the current uncommitted AUTH-06 design,
requirements, traceability, backlog and progress changes on
`docs/auth-06-design-review` against `main` at `ea41fa5`. This assistant
authored the original design draft, so this is not the independent
revalidation required by the task. The earlier review record is preserved.
No application code, provider operation or deployment was reviewed as
implemented behavior.

### Prior findings

- **AUTH06-R01 — Correction present; independent verification outstanding.**
  The revised design describes an empty-group first-login path using a group
  link or opaque code, account/group-bound proof, generic responses and a
  two-group walkthrough with separate decisions.
- **AUTH06-R02 — Correction present; independent verification outstanding.**
  Owner-only ambiguity review now selects or declines a matching profile,
  rechecks proof and candidates, and addresses shared contacts, existing
  links and concurrent approvals.
- **AUTH06-R03 — Correction present; independent verification outstanding.**
  FR-22 now reflects D148 while retaining D129 membership invitations. The
  walkthrough specifies denial for both legacy Player entry modes; it is a
  design assertion, not a runtime test.

### Acceptance and validation

- **AC-AUTH-06 — Not verified.** The draft contains the flow and a matrix for
  the D148 game sections, roles, UI, API and realtime. Independent review of
  the revised flow and matrix remains required.
- **TC-AUTH-06 — Not verified.** The draft contains the requested synthetic
  two-account/two-group scenarios and implementation/regression follow-ups.
  Their revised design walkthrough still needs independent revalidation; no
  runtime walkthrough is claimed.
- **Prerequisites — Verified from recorded evidence.** AUTH-02 is complete
  and GRP-01 complete locally; hosted and provider limitations remain as
  recorded in [progress](../progress.md).
- **Passed:** `python -m unittest discover -s .\tools\tests -p test_check_docs.py`
  (13 tests), `python .\tools\check_docs.py` (99 files), and
  `git diff main --check` plus `git diff --no-index --check -- NUL <file>`
  for each untracked AUTH-06 design, learning and review file. Git reported
  line-ending conversion warnings, not whitespace failures. Checks ran before
  this entry was appended.
- **Not verified:** Independent revalidation, runtime enforcement, migration,
  live provider proof, SMS costs/delivery and hosted CI for this working tree.
  These provider and runtime items are separate implementation gates, not
  additional claims of AUTH-06 design acceptance.

**Decision — Not ready.** The three corrections remain pending independent
verification. Keep AUTH-04 paused and AUTH-06 in progress. This recheck does
not authorize fixes, status changes, a commit, push or deployment.

## 2026-12-29 — Codex independent revalidation

**Scope.** Reviewed the revised working tree on `docs/auth-06-design-review`
against `main` at `ea41fa5`, including untracked drafts and prior reviews.
Confirmed AUTH-02 completion and GRP-01 local completion from progress.
Compared AUTH-03 invitation decisions, group policy and game queries with
the proposed migration. The user authorized independent review only.

### Findings and retest

- **AUTH06-R01 · P1 · Resolved.** [First login](../auth-06-account-access-design.md#L28)
  gives A a route from an empty group list. Invalid codes and cross-session
  proof yield no claim. Separate proof and decisions in G1 and G2 expose
  only approved G1, with no preapproval directory or match disclosure.
- **AUTH06-R02 · P2 · Resolved.** [Manual review](../auth-06-account-access-design.md#L46)
  handles split matches and shared numbers. The owner can decline or
  explicitly approve one proof-bound selection. Changed candidates force
  review. Serialization and uniqueness protect both sides of the link,
  preserving an existing link and preventing competing approvals from
  creating duplicates. Disputes remain under D128.
- **AUTH06-R03 · P2 · Resolved.** [FR-22](../requirements.md#L29) preserves
  D129 invitation approval. The [legacy modes case](../auth-06-account-access-design.md#L114)
  denies both direct writes and requests under each saved mode without
  changing balances. Current policy still needs the documented migration.

### Acceptance and validation

- **AC-AUTH-06 — Passed.** Traced sign-in through owner decision and access.
  The matrix covers all three roles across UI, API and realtime for roster,
  buy-ins, returns, expenses, splits, reversals, adjustments, results and
  settlement instructions. Participating Players can read all participants'
  data in those sections. Writes, settlement commands and unrelated access
  remain restricted. Migration and regression follow-ups are recorded.
- **TC-AUTH-06 — Passed as a design walkthrough.** Reviewed all 14 cases
  with A/B and G1/G2. In addition to the retests above, verified expected
  outcomes for either contact alone, absent, incorrect or unverified proof,
  deduplication when both match, number changes and reassignment, stale
  decisions, denial, preserved history, unrelated games, denied commands,
  revocation during delivery, cache invalidation and reconnect.
- **Passed.** `python -m unittest discover -s .\tools\tests -p test_check_docs.py`
  (13 tests), `python tools/check_docs.py` (99 files), `git diff main --check`
  and `git diff --no-index --check -- NUL <file>` for each untracked draft
  and review. The latter returned 1 for differing files with no whitespace
  diagnostics. Git warned about line-ending conversion.
- **Outside design acceptance.** No runtime tests, provider proof, SMS
  delivery or cost validation, migration execution or hosted CI verification.
  Expiry, retry and spend limits remain release decisions.

**Decision — Ready** for AUTH-06 design acceptance. No open findings.
No task closure, AUTH-04 start, fixes, publication or deployment authorized
by this review.

## 2026-12-29 — Copilot follow-up review

**Scope and independence.** Rechecked the current uncommitted AUTH-06 design,
learning notes, requirements, traceability, backlog and progress changes on
`docs/auth-06-design-review` against `main` at `ea41fa5`. This assistant
authored the original draft; this follow-up is not an independent review.
The preceding Codex entry records an independent review of the revised
design and walkthrough. No runtime or provider implementation is claimed.

### Findings and acceptance

- **New findings:** None from this author-side recheck. The preceding
  independent revalidation records AUTH06-R01, R02 and R03 as resolved.
- **AC-AUTH-06:** The preceding independent review records a pass for the
  claim flow and permission matrix. This recheck found the documented D148
  game sections and role, UI, API and realtime boundaries present.
- **TC-AUTH-06:** The preceding independent review records a design
  walkthrough pass. This recheck found the named synthetic scenarios and
  implementation/regression follow-ups documented; no runtime test is claimed.
- **Prerequisites:** AUTH-02 completion and GRP-01 local completion are
  recorded in [progress](../progress.md).

### Validation and decision

- **Passed:** `python -m unittest discover -s .\tools\tests -p test_check_docs.py`
  (13 tests), `python .\tools\check_docs.py` (99 files), `git diff main --check`,
  and `git diff --no-index --check -- NUL <file>` for the untracked design,
  learning and review files. Git reported line-ending conversion warnings.
  Checks ran before this entry was appended.
- **Not verified:** Runtime enforcement, migrations, live provider proof,
  SMS delivery/cost and hosted CI for this working tree. These remain separate
  implementation or release gates, not design acceptance evidence.
- **Status records:** Backlog and progress still say independent revalidation
  is pending; this review does not update task status.

**Decision — Ready** for design acceptance based on the recorded independent
review. This follow-up does not authorize task closure, AUTH-04 work, fixes,
commit, push or deployment.
