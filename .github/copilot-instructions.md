# Copilot instructions

## Repository context

Poker AI is a planned poker-management platform. The repository currently contains project documentation and repository-level configuration, but no application source code; the architecture is a proposal, not an implemented system. The legacy Angular/Ionic application is available beside this repository as `../pkorganizer-mobile` for read-only behavior analysis.

Use [the repository and solution map](../docs/solution-structure.md) to distinguish existing files from planned projects. Do not scaffold future directories outside the authorized task.

## Non-negotiable domain constraints

- Do not infer or silently choose buy-in, expense, currency, precision, rounding, settlement, or historical-correction rules. Consult `docs/requirements.md` and record approved decisions in the decision register and align requirements.
- Financial calculations must be deterministic and server-authoritative. AI and computer vision may not determine financial truth.
- Require explicit user confirmation before any AI-originated financial write.
- Treat legacy calculations as observed behavior only until approved as target behavior.
- Use no personal player data or secrets in code, tests, documentation, prompts, or generated examples.
- Camera images are transient by default; only retain specifically consented training samples under an approved retention policy.

## Architecture constraints

- Follow the proposed Clean Architecture and modular-monolith boundaries in `docs/high-level-design.md`.
- Web and mobile clients call the authenticated API; do not connect clients directly to PostgreSQL or model storage.
- Keep AI orchestration and computer-vision inference behind server-side adapters with explicit authorization and validation.
- Preserve API compatibility and database migration safety; do not assume one process or client version.

## Working instructions

- Before a code task, read the relevant requirements and design documents and identify the phase and acceptance criteria.
- Make focused changes, add tests for introduced behavior, and run the narrowest meaningful validation.
- Never install packages, create cloud resources, or change deployment configuration without explicit scope approval.
- Update docs when implementation changes an accepted contract, security boundary, decision, or operational procedure.

## Approved scope and unresolved policy

Use [D001–D145](../docs/decision-register.md) for approved behavior and [open questions](../docs/open-questions.md) for unresolved rules. Keep the MVP online, group-scoped and web-first. Manual settlement sharing and invitation email are distinct. Defer payment tracking, automated settlement delivery, native clients, offline operation and AI/CV. Start fresh without legacy imports. Follow `PLANS.md` and `docs/roadmap/` for phase gates.
