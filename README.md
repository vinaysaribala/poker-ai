# Poker AI

Poker AI is a planned, modern poker-night management product. It aims to retain the useful profile, game, buy-in, return, balance, settlement, and statistics workflows of the legacy Poker Buddy application while adding real-time web/mobile clients, natural-language commands, voice, and camera-assisted chip recognition.

> **Project status:** Documentation and architecture definition. Application code, cloud resources, and deployment pipelines have not been created.

## Approved scope

Start with a private, online responsive web application. Include authentication, groups, permissions, real-time updates, accounting, settlement instructions, manual sharing and poker-only statistics. Begin with fresh data. Payment tracking is deferred. Offline synchronization, native clients (Android before iOS), AI, voice, automated messaging and vision follow later.

- [145 approved decisions](docs/decision-register.md)
- [Remaining policy and implementation questions](docs/open-questions.md)

## Approved technology direction

- Build the web MVP with React, TypeScript, Vite, Material UI and TanStack Query.
- Use a .NET 10 ASP.NET Core modular monolith with simplified Clean Architecture, REST, OpenAPI, SignalR, EF Core and PostgreSQL.
- Start locally with Docker Compose. Deploy approved milestones to Azure Static Web Apps, Container Apps and PostgreSQL Flexible Server through Terraform and GitHub Actions.

See the [high-level design](docs/high-level-design.md) for system boundaries and [deployment plan](docs/azure-deployment.md) for provider checks, region comparison and spending gates. React Native, AI, speech and Python vision are later milestones. Specific AI providers and model tooling remain candidates.

## Documentation map

- [Repository and solution structure](docs/solution-structure.md) distinguishes the current documentation-only repository from the target logical layout.
- [Legacy application analysis](docs/legacy-application-analysis.md) - source-grounded current behavior and limitations.
- [Requirements](docs/requirements.md) covers approved behavior and proposed acceptance examples.
- [High-level design](docs/high-level-design.md) and [low-level design](docs/low-level-design.md).
- [Database](docs/database-design.md), [API](docs/api-design.md), and [UI/UX](docs/ui-ux-design.md) designs.
- [AI](docs/ai-architecture.md), [ML](docs/ml-architecture.md), and [Azure deployment](docs/azure-deployment.md) architecture.
- [Security](docs/security-design.md) and [testing](docs/testing-strategy.md) strategies.
- [Implementation phases](PLANS.md) and [learning roadmap](docs/learning-roadmap.md).
- [Implementation ADR index](docs/adr/README.md) records future technical choices without replacing approved decisions.
- [Contributor guidance](AGENTS.md) and [Copilot instructions](.github/copilot-instructions.md).
- [AI-assisted development workflows](docs/workflows/README.md) standardize task work
  and independent review across Copilot and Codex.

## Getting started

For project orientation, read this README and the [repository/solution map](docs/solution-structure.md), then follow [AGENTS.md](AGENTS.md) and the phase/task acceptance criteria in [PLANS.md](PLANS.md). Read the [decision register](docs/decision-register.md) and [requirements](docs/requirements.md) before changing behavior. Resolve applicable open questions and obtain required approval before implementation. The legacy analysis documents observed behavior only. Do not copy legacy data or credentials.

To start the approved local PostgreSQL dependency, follow [Local development](docs/local-development.md).
At this stage, Docker Compose provides the database only; API and web commands are
available only after their approved implementation tasks create those projects.

Run the current repository checks using the [quality-gate guide](docs/quality-gates.md).
API-01 establishes the first runnable ASP.NET Core foundation under [backend/src/Poker.Api](backend/src/Poker.Api);
run the [quality-gate guide](docs/quality-gates.md) for restore, format, build and contract tests.
FND-04 preparation and the non-provisioning infrastructure boundary are documented in the
[infrastructure runbook](docs/infrastructure-runbook.md).
