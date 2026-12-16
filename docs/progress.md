# Project progress

## Current status

**Stage:** Approved architecture baseline translated into a dependency-driven implementation roadmap. **Application implementation has not started.**

- Approved decisions: D001–D145.
- Business simulations: financial, expense distribution, rejoining/reversals, statistical reporting and payment optimization have been approved; outstanding simulation discrepancies: **0**.
- Roadmap revised under the approved review package. CR-01–03, HR-01–08, MR-01–07 and LR-01–03 are addressed in planning. Implementation evidence is outstanding.
- Existing application: remains read-only; no legacy application files changed.
- New repository: no application code, dependencies or migrations added by this roadmap.
- External actions: no GitHub issues created; no Azure resources provisioned; no commits or pushes.

## Milestone status

| Milestone | Status | Exit evidence still required |
|---|---|---|
| M0 Local development foundation | Planned | Clean-checkout setup, local health, checks, plan-only IaC validation. |
| M1 Responsive React UI prototype | Planned | Synthetic walkthrough at responsive breakpoints with accessibility checks. |
| M2 Functional online core | Planned | Identity proof, role/cross-group matrix, group/game flow and realtime resync. |
| M3 Financial and settlement validation | Planned | Both statistical bases, local recovery, security, sharing, financial fixtures and optimizer oracle pass. |
| M4 First Azure deployment | Gated | AZ-01 region/provider/tier/budget approval, explicit provisioning authorization, isolated deployment and rollback evidence. |
| M9 Production-ready release | Required after M4 before real use | Hosted T18, PRV-05, AZ-03, security/privacy, availability/performance/recovery and signed release gates. |
| M5 AI-enabled application | Deferred | Q16 detail and separate streaming approval, model/privacy/cost gates and evaluation evidence. |
| M6 Native mobile application | Deferred | Web core stable; Android parity before iOS. |
| M7 Computer-vision integration | Deferred | Approved capture/consent/threshold policy and safe fallback. |
| M8 Custom ML model deployment | Deferred | Approved consented data, reproducible evaluation, gated promotion/rollback. |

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

Next planning checkpoint is M0. Start with FND-01 only when implementation is authorized. No product decision was added or reopened.

