# Project progress

## Current status

**Stage:** Approved architecture baseline translated into a dependency-driven implementation roadmap. **Application implementation has not started.**

- Approved decisions: D001–D145.
- Business simulations: financial, expense distribution, rejoining/reversals, statistical reporting and payment optimization have been approved; outstanding simulation discrepancies: **0**.
- Roadmap: task cards, dependency graph, milestone gates, learning roadmap, Azure cost roadmap, testing plan and traceability prepared.
- Existing application: remains read-only; no legacy application files changed.
- New repository: no application code, dependencies or migrations added by this roadmap.
- External actions: no GitHub issues created; no Azure resources provisioned; no commits or pushes.

## Milestone status

| Milestone | Status | Exit evidence still required |
|---|---|---|
| M0 Local development foundation | Planned | Clean-checkout setup, local health, checks, plan-only IaC validation. |
| M1 Responsive React UI prototype | Planned | Synthetic walkthrough at responsive breakpoints with accessibility checks. |
| M2 Functional online core | Planned | Identity proof, role/cross-group matrix, group/game flow and realtime resync. |
| M3 Financial and settlement validation | Planned | Approved simulations and optimizer oracle pass with zero unexplained discrepancy. |
| M4 First Azure deployment | Gated | AZ-01 region/provider/tier/budget approval, explicit provisioning authorization, deployment/rollback/restore evidence. |
| M5 AI-enabled application | Deferred | Q16/Q17 detail, model/privacy/cost gates and evaluation evidence. |
| M6 Native mobile application | Deferred | Web core stable; Android parity before iOS. |
| M7 Computer-vision integration | Deferred | Approved capture/consent/threshold policy and safe fallback. |
| M8 Custom ML model deployment | Deferred | Approved consented data, reproducible evaluation, gated promotion/rollback. |
| M9 Production-ready release | Planned after milestones | Security/privacy, availability/performance/recovery and signed release gates. |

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

