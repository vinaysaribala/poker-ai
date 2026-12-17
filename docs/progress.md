# Project progress

## Current status

**Stage:** M0 — FND-01 complete; FND-02 in progress (local development configuration only). No application source code has been created.

- Approved decisions: D001–D145.
- Business simulations: financial, expense distribution, rejoining/reversals, statistical reporting and payment optimization have been approved; outstanding simulation discrepancies: **0**.
- Roadmap revised under the approved review package. CR-01–03, HR-01–08, MR-01–07 and LR-01–03 are addressed in planning. Implementation evidence is outstanding.
- Existing application: remains read-only; no legacy application files changed.
- New repository: no application code, dependencies or migrations added. FND-01 added repository documentation and `.editorconfig`; FND-02 added PostgreSQL Compose configuration, local-only environment guidance and setup documentation.
- FND-01 was committed locally as `88def29`. The independent review and corrections created no commit, push, GitHub issue or Azure resource.

## Milestone status

| Milestone | Status | Exit evidence still required |
|---|---|---|
| M0 Local development foundation | In progress — FND-01 complete | FND-02–04, local health/checks and plan-only IaC validation remain. |
| M1 Responsive React UI prototype | Planned | Synthetic walkthrough at responsive breakpoints with accessibility checks. |
| M2 Functional online core | Planned | Identity proof, role/cross-group matrix, group/game flow and realtime resync. |
| M3 Financial and settlement validation | Planned | Both statistical bases, local recovery, security, sharing, financial fixtures and optimizer oracle pass. |
| M4 First Azure deployment | Gated | AZ-01 region/provider/tier/budget approval, explicit provisioning authorization, isolated deployment and rollback evidence. |
| M9 Production-ready release | Required after M4 before real use | Hosted T18, PRV-05, AZ-03, security/privacy, availability/performance/recovery and signed release gates. |
| M5 AI-enabled application | Deferred | Q16 detail and separate streaming approval, model/privacy/cost gates and evaluation evidence. |
| M6 Native mobile application | Deferred | Web core stable; Android parity before iOS. |
| M7 Computer-vision integration | Deferred | Approved capture/consent/threshold policy and safe fallback. |
| M8 Custom ML model deployment | Deferred | Approved consented data, reproducible evaluation, gated promotion/rollback. |

## FND-01 evidence

- **Status:** Complete; documentation and repository configuration only.
- **Artifacts:** [repository/solution structure](solution-structure.md), [ADR index](adr/README.md), root `.editorconfig`, [FND-01 learning notes](learning/FND-01-foundation-notes.md), and updated root navigation/guidance.
- **AC-FND-01:** Current tree and target logical layout are clearly distinguished; no runnable application components are claimed; API/domain/UI/vision ownership boundaries match the approved design.
- **Clean checkout.** Verified that the index matched `88def29`, then exported all 34 tracked files with `git checkout-index --all` into an empty temporary directory. Followed the README through the solution map, contributor guidance, plan, backlog, decisions, requirements, ADR index and learning notes. The only non-Markdown file was `.editorconfig`.
- **Independent review.** The original commit had an extra blank line at the end of the learning notes. The follow-up corrects that and the evidence record, labels Expo and FastAPI as candidates and explains editor versus Git line endings. No Git conversion policy changed.
- **TC-FND-01.** The corrected tree passes relative link, Markdown fence, EditorConfig and whitespace checks. Compare the full task with `git diff --check fe1f72b`. The boundary walkthrough confirms D142 ownership and no client or model authority over financial operations.
- **Scope.** No application project exists to build or test. M0 remains in progress.

## Open decisions and blockers

- Q10: provider compatibility and detailed recovery procedures.
- Q12: inactive owner/group, training deadline, provider retention and audit details.
- Q13: final Azure region, tier, budget and paid provisioning remain unapproved.
- Q14: offline behavior and conflict resolution.
- Q15: provider-supported destinations, delivery retry/fallback/opt-out and cost.
- Q16: AI batch/voice behavior, retention/locales and evaluation gates.
- Q17: vision thresholds, capture conditions, licensing, retention and model deletion effects.
- Q18: post-MVP ordering, scheduling/templates and public registration safeguards.
- Provider lifecycle: Microsoft recommends against onboarding new Azure Communication Services Email workloads due to its 2028 standalone-service retirement. Keep invitation/provider implementation gated pending a supported provider decision.

These are phase-specific gates; they do not prevent independent local foundation, UI prototype or core development that does not depend on them.

## Roadmap records

- [Implementation roadmap](roadmap/implementation-roadmap.md)
- [Task backlog](roadmap/implementation-backlog.md)
- [Dependency graph](roadmap/task-dependencies.md)
- [Milestones](roadmap/milestones.md)
- [Requirements/decision traceability](roadmap/requirements-traceability.md)
- [Learning roadmap](roadmap/learning-roadmap.md)
- [Azure cost roadmap](roadmap/azure-cost-roadmap.md)
- [Testing roadmap](roadmap/testing-roadmap.md)

## Progress update procedure

When implementation is authorized, update this file after each milestone with the completed task IDs, acceptance/test evidence, simulation discrepancies, open-question changes, deployment/cost evidence and demonstrated learning outcomes. Keep task status in the backlog/project tracker and do not mark a milestone complete based on documents alone.

## Approved review corrections

| Review findings | Verification point |
|---|---|
| CR-01, CR-03, MR-04 | LED-02 accepts excess counts. TXN-01 and MNY-01 establish atomicity and signed rounding before entries. |
| CR-02, HR-08, MR-01 | M0 is local foundation. M3 uses local T18. M4 staging precedes hosted replay and M9 owner release. |
| HR-01, MR-02, MR-03 | Independent SET-02/03 branches feed SET-04. TST-02 covers D145 and the versioned 14,641-vector recipe. |
| HR-02–04 | PART-01 and ADJ-03 feed REC-01 before SET-05. REP-02 is required by TST-01 and PROD-03. |
| HR-05, LR-03 | Estimate complete cards and track learning separately. Recalibrate at M0 and M1. |
| HR-06–07 | AUTH-04/05, REAL-01 and PRV-03/04 test recovery, contested claims, revocation, deletion and support. |
| MR-05 | AZ-01 compares personal usage and continuous compute before requesting approval. |
| MR-06–07 | Q16 gates AI and speech. Q17 gates vision and training. Q18 governs future ordering. |
| LR-01–02 | Scope task references to applicable decisions. Issue titles and branches are optional. |

M0 remains in progress. FND-02 added `compose.yaml`, `.env.example`, `.gitignore`, the local-development guide and learning notes. On the existing Windows development machine, Docker Compose validated the configuration, started PostgreSQL healthy on loopback, and confirmed readiness. A separately named disposable Compose project preserved a synthetic row through stop/start and lost it after a volume reset; its resources were removed. The main local database volume was not reset. A clean-machine smoke test remains outstanding, so FND-02 is not yet complete. API health remains an M0 integration check for API-01. FND-03, FND-04 and the remaining M0 evidence are not complete. No product decision was added or reopened.

