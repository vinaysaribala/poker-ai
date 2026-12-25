# Implementation plan

This roadmap operationalizes the approved baseline; it does not change it. Decision register [D001–D145](docs/decision-register.md) is authoritative. Current implementation status and unresolved gates are in [progress](docs/progress.md).

## Roadmap documents

- [Implementation phases and critical path](docs/roadmap/implementation-roadmap.md)
- [Task-level backlog](docs/roadmap/implementation-backlog.md)
- [Dependency graph](docs/roadmap/task-dependencies.md)
- [Milestones and demonstration gates](docs/roadmap/milestones.md)
- [Requirements and decision traceability](docs/roadmap/requirements-traceability.md)
- [Learning roadmap](docs/roadmap/learning-roadmap.md)
- [Azure costs and deployment stages](docs/roadmap/azure-cost-roadmap.md)
- [Testing and simulation roadmap](docs/roadmap/testing-roadmap.md)
- [Mentor-led development workflow](docs/workflows/development-workflow.md)
- [Independent code-review workflow](docs/workflows/code-review-workflow.md)
- [AI assistant prompts and Codex skills](docs/workflows/README.md)

## Delivery sequence

1. Establish local development, repo quality gates, and responsive React prototypes.
2. Build PostgreSQL/EF Core, .NET/OpenAPI, identity, group isolation, roles and invitations.
3. Implement groups, profiles, immediate games and authorized online realtime updates.
4. Establish TXN-01 and MNY-01 component readiness before implementing the ledger, purchases/returns, expenses, participation changes, reversals and reconciliation. MNY-01 completion still requires its REC-01 preview evidence.
5. Implement custom/automatic/hybrid settlement, exact/greedy optimization, REC-01 reconciliation, confirmation, history and revisions.
6. Complete statistics, sharing, privacy, regression and local MVP validation including local restore (M3).
7. Deploy approved isolated Azure staging (M4). Prove hosted deletion replay, recovery, security and performance before owner release (M9). Prepare Terraform and CI/CD earlier, but provision only after the cost/security/recovery gate.
8. Schedule future capabilities separately under Q14–Q18 after hosted MVP release. Android precedes iOS. Optional streaming and vendor choices require separate approval.

## Non-negotiable gates

- Financial calculations follow the approved rules and simulation examples; no client or AI model is authoritative.
- Every financial write is authorized, version-checked, idempotent and auditable; all settlement instructions require review/confirmation.
- Keep the MVP online, group-scoped, fresh-start and web-first. No legacy import, payment tracking, automated settlement delivery, offline support, native app, AI or CV in MVP.
- Resolve only the open questions relevant to a phase (Q10–Q18, provider/region/tier/budget and recovery details); do not reopen approved decisions.
- Reuse Game 01, Games 02–05, T10–T18, and the 14,641-vector exhaustive settlement simulation as regression evidence.
- No GitHub issues, application code, dependency installation, cloud provisioning, commit or push are part of this documentation roadmap.

See `docs/roadmap/implementation-roadmap.md` for phase descriptions, parallel work, effort assumptions and critical dependencies.
