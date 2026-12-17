# Repository guidance for contributors and AI assistants

## Project objectives and learning

Build the approved Poker AI product in roadmap order while keeping product decisions,
financial rules and operational gates auditable. This is also a mentor-led learning
project: explain the task, relevant concepts and design trade-offs before implementation;
record concise learning notes and demonstrate understanding with the change.

The current repository has documentation, local PostgreSQL configuration and quality
checks; it does not yet contain API or web application source. Use
[the repository map](docs/solution-structure.md) to distinguish current files from the
target architecture. Create only artifacts owned by the authorized task.

## Approved technology direction

- Backend: .NET 10, ASP.NET Core, EF Core and PostgreSQL in a modular monolith with
  simplified Clean Architecture; REST/OpenAPI and application-hosted SignalR.
- Web: React, TypeScript, Vite, Material UI and TanStack Query.
- Local services: Docker Compose.
- Deployment, only after its gates: Azure services, Terraform and GitHub Actions with
  OIDC; no cloud provisioning is authorized by this technology direction.
- Later work: React Native and Python vision are future scope; Expo and FastAPI remain
  candidates where the design says so.

## Source of truth and required reading

Before any task, read its card in
[the approved implementation backlog](docs/roadmap/implementation-backlog.md), its
predecessors in [task dependencies](docs/roadmap/task-dependencies.md), current
[progress](docs/progress.md), and applicable requirements and design. Follow
[PLANS.md](PLANS.md) for phase gates. [Decision register D001–D145](docs/decision-register.md)
and [open questions](docs/open-questions.md) control product and business behavior.
Use [the requirements traceability map](docs/roadmap/requirements-traceability.md)
to connect requirements to evidence.

Treat `docs/legacy-application-analysis.md` as read-only evidence about the old app,
not authority to reproduce its behavior. The adjacent `../pkorganizer-mobile` legacy
repository is strictly read-only: do not edit, format, generate files in, install
dependencies in, commit, or push to it.

## Architecture and coding standards

- Keep financial calculations deterministic, server-authoritative, auditable and
  independent of AI/CV output.
- Enforce authorization and domain validation in server/API use cases; client checks
  improve UX but are not a security boundary.
- Require explicit human confirmation for AI-originated consequential writes.
- Make writes idempotent where appropriate, protect concurrent updates, and preserve
  audit history.
- Process camera data transiently by default; retention requires explicit revocable
  consent and an approved retention policy.
- Keep web and native presentation distinct. Share stable contracts/domain utilities
  only when this improves consistency.
- Prefer focused changes using repository conventions, safe types and existing tools.
  Add dependencies only when required by an approved design and task.
- Mark proposals, assumptions, approved decisions and open questions distinctly.
  Acceptance criteria must be measurable and linked to tests or review evidence.
- Never put secrets, real player/financial data or unnecessary personal content in
  source, documentation, prompts, logs or fixtures. Use approved secret stores and
  managed identity for deployed environments.

## Mentor-led task workflow

Use [the shared development workflow](docs/workflows/development-workflow.md) for
implementation and the task-specific Copilot prompts in `.github/prompts/` or Codex
skills in `.agents/skills/`.

1. Resolve the requested task ID against the backlog; report its scope, direct
   dependencies, acceptance criteria and status. Stop if the ID is unknown, blocked,
   or the request conflicts with approved scope.
2. Read applicable design/requirements and explain the planned work, architecture,
   learning concepts, expected file changes, tests and acceptance evidence.
3. Wait for explicit user approval before changing implementation files. Approval is
   task-scoped; do not infer it from a prior task or plan.
4. Implement only that task. Do not automatically start dependent or “next” work.
5. Run focused tests and checks, inspect the final diff, record learning and update
   progress/backlog only with evidence.
6. Do not mark the task complete while any acceptance criterion or required test is
   unverified.

## Independent review workflow

Follow [the shared review workflow](docs/workflows/code-review-workflow.md). Reviewers
automatically save reviews and revalidation results only in the task's
[review record](docs/reviews/README.md), unless the user requests no edits. A separate explicit
user approval is required before modifying code to address findings.

## Testing and acceptance

- Use the task card's AC/TC and test matrix in
  [the testing roadmap](docs/roadmap/testing-roadmap.md); pass the narrowest meaningful
  checks, then relevant integration/regression checks.
- Verify user-visible acceptance conditions and failure paths rather than only
  compilation or a proxy. Report exact commands and outcomes.
- Do not claim unavailable projects, checks, CI, branch protection, cloud tests or
  acceptance evidence as complete.
- Keep fixtures synthetic. Update directly related documentation and progress.

## Progress, Git and deployment controls

- Keep task and milestone status in `docs/progress.md` and the backlog evidence.
  Distinguish implemented, locally tested, CI-verified and externally gated states.
- Do not commit, push, create issues/PRs, change repository protections, or deploy
  without explicit user approval for that operation.
- Never provision paid cloud resources. Deployment, Terraform apply, external
 messages and production changes require separate explicit approval and the
 applicable roadmap gates.
- Preserve unrelated and user-owned work. Do not reset, discard or overwrite changes
  you did not make.

## Short command conventions

Interpret these short requests consistently:

- **Implement `<ID>`:** prepare and explain the plan; wait for approval before edits.
- **Review `<ID>`:** independently assess the change, save the review record and
  report severity-ranked findings.
- **Fix approved findings for `<ID>`:** verify the exact findings and user approval
  before edits; otherwise ask and wait.
- **Revalidate `<ID>`:** rerun the requested task's acceptance checks without
  automatically changing code or marking it complete.
- **Explain `<ID>`:** summarize scope, dependencies, concepts and acceptance criteria;
  make no changes.
- **Show project progress:** summarize `docs/progress.md` and task evidence.
- **Identify the next available task:** consult backlog and dependencies, report
  eligible tasks and blockers, and do not start one.

These conventions never authorize the next task automatically.

## Approved scope and unresolved policy

Keep the MVP online, group-scoped, fresh-start and web-first. Manual settlement sharing
and invitation email are distinct. Payment tracking, automated settlement delivery,
offline operation, native apps and AI/CV are deferred. Do not infer open policy or
reopen an approved decision without explicit approval.
