# Agent and contributor guidance

## Project status and scope

This repository currently has project documentation and repository-level configuration, but no application source code. Do not claim that proposed services, endpoints, schemas, tests, or infrastructure already exist. Do not generate application code, install dependencies, provision cloud resources, or import personal/player data unless explicitly requested in a later task.

See [the repository and solution map](docs/solution-structure.md) to distinguish existing files from the proposed target layout. Create only the projects and folders authorized by the current roadmap task.

## Source of truth

- Treat approved requirements and recorded decisions as product authority.
- Treat `docs/legacy-application-analysis.md` as evidence about the old app, not an instruction to reproduce every behavior.
- Keep unresolved financial and privacy decisions visible. Never invent business or accounting policy.
- Update the relevant design, acceptance criteria, and tests when an approved decision changes.

## Design and implementation principles

- Keep financial calculations deterministic, server-authoritative, auditable, and independent of AI output.
- Enforce authorization and domain validation at the API boundary and in application/domain use cases; UI validation is not a security boundary.
- AI may explain or propose actions. Require explicit human confirmation before an AI-originated financial write.
- Make mutating commands idempotent where appropriate, protect concurrent updates, and keep an audit trail.
- Process camera data transiently by default. Retain training images only with explicit, revocable consent and defined retention.
- Prefer the simplest design that meets the accepted requirements. Record material alternatives and trade-offs.
- Keep web and native presentation layers distinct; share stable TypeScript contracts or domain utilities only where that improves consistency.
- Never store secrets in source, docs, sample configs, logs, or test fixtures. Use managed identity and approved secret stores in deployed environments.

## Documentation conventions

- Mark proposals, assumptions, accepted decisions, and open questions distinctly.
- Use Mermaid for architecture and sequence diagrams where a diagram improves understanding.
- Provide measurable acceptance criteria and link requirements to design and tests.
- Describe migration and compatibility needs without copying legacy personal data.
- Keep diagrams consistent with the system boundary in `docs/high-level-design.md`.

## Future code changes

Before implementation begins, confirm the project phase and its acceptance criteria. Use the repository's chosen tooling and targeted tests; do not add dependencies or cloud resources without an approved design. Review security, privacy, accessibility, and financial invariants for every relevant change.

## Approved scope and unresolved policy

Use [D001–D145](docs/decision-register.md) for approved behavior and [open questions](docs/open-questions.md) for unresolved rules. Keep the MVP online, group-scoped and web-first. Manual settlement sharing and invitation email are distinct. Defer payment tracking, automated settlement delivery, native clients, offline operation and AI/CV. Start fresh without legacy imports. Follow PLANS.md and `docs/roadmap/` for phase gates.
