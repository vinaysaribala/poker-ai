# Implementation milestones

Milestones are evidence gates, not dates. Demonstrations use synthetic accounts and data only. Any cloud provisioning requires the independent approval in AZ-01/AZ-02. Every milestone exit also requires updated traceability, documented learning notes and no unapproved financial behavior.

| ID | Milestone | Includes | Measurable exit criteria | Demonstration plan |
|---|---|---|---|---|
| M0 | Local development foundation | FND-01–04, API-01 foundation, DB-01 baseline | A clean checkout follows the documented commands; local services report healthy; project checks run; CI rejects an intentional failing check; Terraform can be validated/planned without apply. | Start local services, show API health/OpenAPI, run checks, demonstrate blocked CI failure and a safe plan-only IaC review. |
| M1 | Responsive React UI prototype | UX-01–03 | Prototype covers sign-in shell, group context, immediate-game path and financial entry patterns at phone/tablet/desktop widths; keyboard/focus/errors/empty/loading states reviewed; uses only synthetic fixtures. | Walk through desktop and narrow viewport; submit valid/invalid values; show focus order and error handling. |
| M2 | Functional online core | M0, M1, AUTH-01–05, GRP-01, GAME-01, REAL-01 | Demonstrate all three sign-ins and approved Q10 recovery, owner acceptance, disputed claims, role boundaries and immediate live revocation. | Revoke a connected user, publish another event and reconnect. Verify zero protected events or reads after revocation. |
| M3 | Local web MVP | M2, TXN-01, MNY-01, LED, EXP, PART, ADJ, SET, REC, HIST, REP, SHR, PRV-01–04, TST-01–03 | Games 01–05, T10–T17 and local T18, 14,641 vectors, security, personal export and accessibility checks pass. No cloud dependency. | Replay Game 05, compare reporting bases, inject a failed ledger write and restore an isolated local backup with deletion replay. |
| M4 | First Azure staging deployment | M3, AZ-01/02, CI-01, FND-04 | Explicit provider, location, tier, budget and provisioning approvals. Verify 50/80/100% alerts, protected OIDC deployment, migration, isolation and rollback with synthetic data. | Show plan, deployment smoke results and cleanup path. Keep staging isolated through hosted recovery tests. |
| M9 | Hosted MVP release before any real users | M4, PRV-05, hosted T18, AZ-03, PROD-01–03, all in-scope test/trace rows | No unresolved critical/high security issue without explicit risk approval; load/SLO and restore goals meet approved targets; privacy/retention/accessibility gates pass; operator runbooks, budget alerts and rollback are usable. | Role-based end-to-end demo, monitoring/alert drill, backup restore/deletion replay, incident/rollback tabletop and signed release checklist. |
| M5 | AI-enabled application | AI-01–04 under Q16, AI-05 only if separately approved | Read-only evaluation set has recorded accuracy/abstention results; tool calls are typed, authorized and confirmed; cancellation/failure/spend caps pass; speech/realtime use approved retention and costs. | Demonstrate a read-only query, ambiguous request abstention, a proposed financial change requiring confirmation, and safe cancellation/provider failure. |
| M6 | Native mobile application | MOB-01–03 | Android then iOS complete the approved online web workflows; API/role parity, secure token storage, accessibility and reconnect pass on real or representative devices. | Demonstrate Android online game flow and then iOS parity; include expired-session and reconnect behavior. |
| M7 | Computer-vision integration | CV-01/02 | Capture consent and correction/deletion pass; supported image conditions and confidence threshold are approved; unsupported/low-confidence input safely falls back; model does not mutate financial state. | Capture synthetic/approved chip scenes, show recognized values, user correction, low-confidence fallback and consent withdrawal. |
| M8 | Custom ML model deployment | ML-01/02 | Only consented/versioned data used; dataset/model lineage and evaluation report exist; gated promotion, monitoring, rollback and deletion propagation are demonstrated. | Reproduce training/evaluation from a pinned version; promote a candidate in a non-production environment, trigger rollback, show drift/lineage evidence. |

## Milestone gates and sequencing

- M1 may overlap with M0 but may not claim production-ready functionality.
- M2 is the first online vertical slice; financial operations should land only after server authorization and data ownership are verified.
- M3 is the local MVP gate. Passing code tests without approved scenario parity is insufficient.
- M4 is explicitly conditional: the user must authorize provisioning after reviewing AZ-01 cost/provider/region decisions. No roadmap text itself grants that permission.
- M5, M6, M7 and M8 can be scheduled after M9 subject to Q18; they do not block MVP.
- Offline capability, messaging, scheduled games, public use and any other unresolved Q14/Q15/Q18 scope require a separate explicit decision before a milestone is added.

## Release evidence

M9 keeps its existing ID and precedes all optional milestones. Require the [test targets](testing-roadmap.md), owner sign-off, isolated restore within four hours with at most 15 minutes of loss and verified replay before opening access. Record monitoring coverage before release and measure 99.5% availability over each full month. Never claim a monthly result from a short smoke test.

M5 requires approved Q16 evaluation thresholds before provider use. M6 requires Android before iOS. M7 and M8 require Q17 thresholds, consent and deletion evidence. Repeat applicable production controls before releasing any extension.

