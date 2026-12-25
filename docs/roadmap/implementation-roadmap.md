# Implementation roadmap

## Purpose and baseline

This is the execution roadmap for the approved architecture and requirements; it is not a new approval round. The source of truth is [requirements](../requirements.md), [decision register D001–D145](../decision-register.md), [high-level design](../high-level-design.md), [low-level design](../low-level-design.md), [database design](../database-design.md), [API design](../api-design.md), [security design](../security-design.md), [testing strategy](../testing-strategy.md), [open questions](../open-questions.md) and approved simulations [Game 01](../game-01.md) and [Games 02–05](../games-02-05.md).

The sequence deliberately ships an online, private, group-scoped web MVP before native, offline, AI, vision or ML work. Financial business rules remain server-side and deterministic. Every phase is gated by task acceptance criteria and the traceability ledger; use the [backlog](implementation-backlog.md) for individual task cards and the [dependency graph](task-dependencies.md) for prerequisites.

## Scope boundary

**MVP:** fresh-start (no legacy import), private groups, responsive web, account/profile/group management, immediate games, player/participant lifecycle, buy-ins/returns/expenses/adjustments, custom/automatic/hybrid settlement, review and confirmation, history/statistics, consent-based manual sharing, online realtime, privacy and retention controls.

**Candidate work after hosted release, subject to Q18:** Android then iOS; separately approved offline capability; text AI and function calling; speech and separately approved conversational streaming; camera recognition and custom model training; scheduled games, automated notifications and public expansion. Payment tracking and automatic settlement delivery remain excluded unless an approved decision changes that scope.

**Do not silently decide:** unresolved Q10–Q18, provider/region/tier, detailed recovery objectives, audit/retention operations, model/vision thresholds, offline conflict semantics and post-MVP release order. Resolve only the gate relevant to a phase.

## Phases and task groups

| Phase | Goal and work | Exit gate | Parallel work |
|---|---|---|---|
| A. Local foundation | FND-01–04 establish boundaries, local Docker workflow, CI quality gates and IaC/release guardrails. UX-01–03 create the accessible design system, responsive shell and validated financial entry prototypes. | Local environment and prototype are reproducible; architecture boundaries and quality checks are reviewed. | UX-01/02 can proceed while local tooling is prepared; FND-04 and UX-03 follow their listed prerequisites. |
| B. Data/API/identity | DB-01, API-01, AUTH-01–05 establish schema, contracts, validated identity, role-based group isolation and invitation/claim. GRP-01 and GAME-01 implement group settings and immediate game/roster lifecycle. REAL-01 adds secure online synchronization. | An authorized user can create a group/game and observe server-backed changes; negative cross-group tests pass. | Contract design and identity provider research can overlap; groups/game require completed authorization and persistence slices. |
| C. Financial core | TXN-01 and MNY-01 component readiness precede LED-01–03, EXP-01–02, PART-01 and ADJ-01–03 for buy-ins/returns, expenses, participation changes, reversals and reconciliation. SET-01–05 add custom/automatic/hybrid settlement, exact/greedy optimization, REC-01 integration and version-bound finalization. HIST-01 and REP-01–02 cover lifecycle and statistics; SHR-01 and PRV-01–04 cover privacy operations. | Local fixtures reconcile with zero unexplained differences; no stale/unauthorized settlement can finalize; traceability evidence is attached. MNY-01 completion still requires REC-01 preview evidence. | Expense recording, return logic and manual adjustment can be developed on shared ledger contracts; integration/reversals must converge before settlement certification. |
| D. Validation and first cloud release | TST-01–03 automate approved simulations and quality/security matrices. AZ-01 closes region/provider/cost gates; FND-04/CI-01 prepare secure deployment; AZ-02 is first provisioning, PRV-05 and AZ-03 prove hosted recovery. PROD-01–03 gate all real use at M9. | Explicit deployment approval; infrastructure budget alerts are active; smoke, rollback, restore and security evidence pass. | TST-02 can run alongside optimizer implementation; cost/provider review proceeds while local MVP is built. No cloud resources before AZ-01 and user authorization. |
| E. Mobile and offline | MOB-01–03 deliver native foundation, Android online parity, then iOS. OFF-01 resolves Q14; OFF-02 implements only approved offline scope. | Platform demos pass online first; offline requires approved conflict/security model and never finalizes stale settlement. | Shared contract/API and design system work is reusable. iOS begins after Android parity experience. |
| F. AI and speech | AI-01 establishes eval and read-only commands; AI-02 adds typed, confirmed tools; AI-03 bounded orchestration; AI-04 speech; AI-05 real-time conversation only after Q16 and separate streaming approval. | Eval, privacy, authorization, cancel/failure and spend-control evidence passes; user explicitly confirms consequential writes. | Evaluation, tool schemas and provider-cost research can proceed in parallel; production actions depend on stable domain API and confirmation. |
| G. Vision and MLOps | CV-01 consented capture; CV-02 inference contract; ML-01 approved data/training pipeline; ML-02 gated model deployment/rollback. | Approved dataset and thresholds exist; model output is non-authoritative; rollback and deletion propagation are demonstrated. | Annotation taxonomy and service-contract work may overlap; collection/training waits for explicit consent/threshold approval. |
| H. Future scope | MSG-01 resolves Q15/provider lifecycle; FUT-01 resolves Q18 public/scheduled/template scope. Repeat the release checks for each expansion. | Record explicit scope choices before estimating new implementation. | Security/privacy review and release documentation can proceed while load/recovery testing runs in an isolated environment. |

## Critical path

The main release dependencies are shown below.

`M0 + M1 → M2 → TXN-01 + MNY-01 component-ready → ledger and participation → adjustments and settlement modes → REC-01 → SET-05 → history → REP-01/02 → sharing and local privacy → TST-01/02/03 → M3 → authorized AZ-02 → PRV-05 → AZ-03 → PROD-01/02 → PROD-03 (M9)`

MNY-01 final completion also requires its REC-01 USD/INR preview comparison;
component readiness does not waive that evidence.

AZ-01, FND-04 and CI-01 independently feed AZ-02. This is a precedence summary. Capacity, approval waits and measured task times determine the calendar-critical path. [Full dependencies](task-dependencies.md) govern parallel work.

`SET-02` (exact optimizer) and `SET-03` (13+ heuristic) must both feed `SET-04`, then `REC-01` and `SET-05`. Regression fixtures should be implemented as each domain rule lands, rather than deferred to a final test phase. The whole approved simulation suite is still a release gate.

## Parallelizable streams

- **Experience:** UX-01/02 can progress while FND-02/03 are prepared; prototypes must use synthetic data.
- **Provider and cloud decision work:** AUTH-01 and AZ-01 are timeboxed research/proof tasks and can proceed while local features are developed. No resource creation is implied.
- **Domain slices:** expense, return and adjustment UI/API work can proceed after shared contracts, with single ownership of shared aggregate/migration areas to avoid merge conflicts.
- **Test engineering:** TST-01 fixtures and TST-02 oracle can be built incrementally against accepted domain interfaces; TST-03 threat/accessibility scenarios can be prepared early.
- **Learning:** phase learning tasks do not block unrelated delivery; retain a small learning note and demo with each vertical slice.
- **Later innovation:** AI evaluation, speech provider research, CV consent design and dataset taxonomy can be researched independently after core semantics; any user data collection or production call remains gated.

## Estimation and planning notes

- Estimate complete cards, including integration, review and tests. Keep 2–4 hours as a focused session. Record pending approval time separately.
- Unknown provider behavior, edge cases, release-region pricing and data recovery constraints require a discovery spike and decision before implementation. Use a short spike with an exit artifact, not an open-ended task.
- Keep financial-domain tasks small and separately reviewable; require a domain rule/test reference in each PR.
- Dependency relationships in [task-dependencies.md](task-dependencies.md) are precedence requirements. Milestone dates should be set only after team capacity and actual task breakdown are known.
- Azure estimates are scenario calculations, not a quotation or approval. See [Azure cost roadmap](azure-cost-roadmap.md).
- No GitHub issues are created by this roadmap. Each backlog card gives a recommended title/branch only.

## Effort and calibration

| Workstream | Cards counted once | Engineering hours |
|---|---|---:|
| Foundation | FND-01 FND-02 FND-03 FND-04 | 16–28 |
| React prototype | UX-01 UX-02 UX-03 | 24–40 |
| Data and API | DB-01 API-01 | 32–48 |
| Identity | AUTH-01 AUTH-02 AUTH-03 AUTH-04 AUTH-05 | 40–64 |
| Online core | GRP-01 GAME-01 REAL-01 | 32–52 |
| Ledger | TXN-01 MNY-01 LED-01 LED-02 LED-03 EXP-01 EXP-02 PART-01 | 44–72 |
| Reconciliation | ADJ-01 ADJ-02 ADJ-03 SET-01 SET-02 SET-03 SET-04 REC-01 SET-05 | 40–64 |
| History and sharing | HIST-01 REP-01 REP-02 SHR-01 | 32–52 |
| Privacy | PRV-01 PRV-02 PRV-03 PRV-04 PRV-05 | 24–40 |
| Validation | TST-01 TST-02 TST-03 PROD-01 PROD-02 PROD-03 | 36–60 |
| Cloud | AZ-01 AZ-02 AZ-03 CI-01 | 32–52 |
| **Hosted MVP total** | **53 cards** | **352–572** |

Reserve 70–145 additional hours for learning, interview exercises and investigation. Combined planning range is 422–717 hours. This excludes deferred features and time waiting for approvals. Track build, test, review and learning separately. After M0 and M1 compare actual hours with card ranges, revise remaining estimates and schedule against available weekly hours. Split work into rule, persistence, UI and evidence sessions as relevant. Do not mark a card done after its first session.

