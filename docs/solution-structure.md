# Repository and solution structure

## Status

The .NET solution lives in [backend](../backend), alongside the [React application](../web). Shared API contracts remain at the repository root.

The approved architecture remains in the [high-level design](high-level-design.md), [low-level design](low-level-design.md), and [decision register](decision-register.md), especially D065–D070 and D142. This map is a navigation aid and does not change that baseline.

## Current repository

```text
/
├── backend/Poker.slnx
├── backend/src/                     # API, Application, Domain and Infrastructure
├── backend/tests/                   # API and database integration tests
├── web/                             # React application and tests
├── contracts/                       # OpenAPI and TypeScript
├── infra/                           # Infrastructure definitions
├── .github/
│   ├── copilot-instructions.md
│   ├── prompts/                     # Reusable Copilot task prompts
│   └── workflows/                   # Repository quality checks
├── .agents/
│   └── skills/                      # Repository-scoped Codex skills
├── docs/
│   ├── adr/                         # Implementation decision index
│   ├── roadmap/                     # Phases, backlog, tests and traceability
│   ├── learning/                    # Mentor-led learning notes
│   ├── workflows/                   # Shared assistant workflows
│   └── *.md                         # Approved requirements, design and evidence
├── tools/                           # Documentation checker and its tests
├── .editorconfig
├── .env.example
├── .gitignore
├── compose.yaml                     # Local services
├── AGENTS.md
├── PLANS.md
└── README.md
```

The current realtime slice is implemented in
[`backend/src/Poker.Api/Realtime`](../backend/src/Poker.Api/Realtime) and
[`backend/src/Poker.Infrastructure/Persistence`](../backend/src/Poker.Infrastructure/Persistence)
for authenticated hub composition and the transactional outbox. The React
connection lifecycle is in [`web/src/realtime`](../web/src/realtime), with the
immediate-game page using REST for authoritative state and SignalR for
invalidation/resynchronization.

Run [quality checks](quality-gates.md) from the repository root. Moving the solution and projects together preserves relative project references. See the [local development guide](local-development.md) for Compose setup.

## Target logical layout

The backend layout follows the proposal in [low-level design](low-level-design.md). Client, ML and infrastructure locations are illustrative organization, not new architecture decisions; confirm exact project paths when those phases are authorized.

```text
backend/src/
├── Poker.Api/                         # ASP.NET Core host, auth, REST, SignalR, composition
├── BuildingBlocks/
│   ├── Domain/                        # Framework-independent domain primitives
│   ├── Application/                   # Use cases, policies, transaction contracts
│   └── Infrastructure/                # EF Core, migrations and external adapters
└── Modules/
    ├── Profiles/
    ├── Games/
    ├── Ledger/
    ├── Insights/
    ├── Collaboration/
    ├── Ai/                            # Server-side AI policy/provider adapter
    ├── Vision/                        # API-side request/review adapter, not model hosting
    └── Notifications/

web/                                   # React, TypeScript, Vite, MUI, TanStack Query
mobile/                                # React Native after MVP. Expo is a candidate.
services/vision/                       # Future Python inference service. FastAPI is a candidate.
backend/tests/
├── Unit/
├── Integration/
├── Contract/
└── Architecture/
infra/                                 # Terraform and deployment workflows, gated milestones
```

## Ownership and dependency boundaries

| Area | Owns | Must not own |
|---|---|---|
| .NET domain/application modules | Authoritative rules, validation, authorization decisions, financial calculations and use cases | React/React Native UI, EF Core details, cloud SDKs, AI-generated financial truth |
| API host | HTTP/SignalR composition, authentication plumbing and application composition | Authoritative rules duplicated from domain modules or direct model-controlled database writes |
| Infrastructure | EF Core persistence, migrations and external provider adapters | Business policy, authorization decisions or ownership of domain rules |
| React web / future native client | Presentation, accessible interactions, server-state requests and user review/confirmation | Authoritative balances, settlement decisions, identity claims or authorization policy |
| Python vision service (later) | Isolated inference and candidate counts/confidence | Direct PostgreSQL writes, final financial values or unreviewed game mutations |
| Tests | Verify domain invariants, integration contracts, authorization, client journeys and architecture constraints | Real player records, secrets, or replacing approved simulation results with implementation output |
| Infrastructure (later) | Repeatable, owner-approved deployment configuration | Unapproved paid resources, long-lived deployment credentials, or hidden environment-specific behavior |

Dependency direction:

```mermaid
flowchart LR
  Web[React web / native clients] --> Api[Authenticated ASP.NET Core API]
  Api --> App[Application use cases]
  App --> Domain[Domain policies]
  Infra[EF Core / provider adapters] --> App
  Infra --> Domain
  Api --> VisionAdapter[Vision API adapter]
  VisionAdapter --> VisionService[Separate Python inference service]
  VisionService -. candidate counts only .-> VisionAdapter
```

Clients do not connect directly to PostgreSQL or model storage. Domain and application rules do not depend on UI, EF Core, Azure SDKs, or an AI model. The .NET application remains a modular monolith; the Python inference service is separate because of its runtime and model lifecycle. The Vision module inside the API is an adapter/review boundary, not a second model host.

## Naming and contribution conventions

- Keep module names aligned with the approved domains in the high-level design. Prefer explicit module/application contracts over cross-module persistence access.
- Use language conventions when projects are created: PascalCase for .NET project/type names, PascalCase for TypeScript components/types and camelCase for values/functions, and Python's conventional snake_case for modules/functions. Reuse an existing project formatter rather than inventing additional style rules.
- Use lowercase kebab-case for documentation filenames where consistent with the existing docs. Keep requirement/decision identifiers stable and link to their source rather than copying approved policy into an ADR.
- Keep public API contracts versioned and generated from the server contract. Shared TypeScript contracts do not make a client authoritative.
- Start work from the [README](../README.md), follow [AGENTS.md](../AGENTS.md), then read the applicable requirements/decisions and roadmap card. Update tests and docs with implementation; use synthetic data.
- FND-01 creates no project files. Use the local setup and quality-gate instructions from their own approved tasks once runnable components exist. Never document a future build/test command as currently executable.

## Tooling baseline

The root [`.editorconfig`](../.editorconfig) sets UTF-8, LF line endings, final newlines, whitespace cleanup and spaces, with four-space indentation for C# and Python and two spaces for other files. Language-specific formatters, analyzers and exact frontend package versions are selected with their implementation tasks; this file does not install or configure them.

EditorConfig guides editors when saving. Git can independently convert line endings during checkout. On Windows, `git ls-files --eol` may show `i/lf` for the indexed file and `w/crlf` for the working copy. Check both before diagnosing formatting changes. No repository-wide Git conversion policy is introduced here.

## Architecture decision records

See the [ADR index and conventions](adr/README.md). D001–D145 and D142 TECH-01–TECH-12 remain the approved product/architecture authority; implementation ADRs may document lower-level choices but cannot silently reopen or replace those decisions.
