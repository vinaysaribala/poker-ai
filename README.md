# Poker AI

Poker AI is a planned, modern poker-night management product. It aims to retain the useful profile, game, buy-in, return, balance, settlement, and statistics workflows of the legacy Poker Buddy application while adding real-time web/mobile clients, natural-language commands, voice, and camera-assisted chip recognition.

> **Project status:** Documentation and architecture definition. Application code, cloud resources, and deployment pipelines have not been created.

## Product direction

- Responsive web client: React, TypeScript, Vite, Material UI.
- Native mobile client: React Native and Expo.
- Backend: ASP.NET Core .NET 10, Clean Architecture, modular monolith.
- Persistence: PostgreSQL and Entity Framework Core.
- AI: Microsoft Foundry and Azure Speech, behind a guarded orchestration boundary.
- Computer vision: Python, FastAPI, YOLO, OpenCV, and PyTorch.
- Operations: Azure managed services, Docker, Terraform, and GitHub Actions.

See [high-level design](docs/high-level-design.md) for the system diagram and boundaries. The stack and cloud service choices are proposals to validate before implementation.

## Documentation map

- [Legacy application analysis](docs/legacy-application-analysis.md) - source-grounded current behavior and limitations.
- [Requirements](docs/requirements.md) - proposed capabilities, acceptance criteria, and business-rule decisions.
- [High-level design](docs/high-level-design.md) and [low-level design](docs/low-level-design.md).
- [Database](docs/database-design.md), [API](docs/api-design.md), and [UI/UX](docs/ui-ux-design.md) designs.
- [AI](docs/ai-architecture.md), [ML](docs/ml-architecture.md), and [Azure deployment](docs/azure-deployment.md) architecture.
- [Security](docs/security-design.md) and [testing](docs/testing-strategy.md) strategies.
- [Implementation phases](PLANS.md) and [learning roadmap](docs/learning-roadmap.md).
- [Contributor guidance](AGENTS.md) and [Copilot instructions](.github/copilot-instructions.md).

## Important business-rule status

The legacy source is evidence of current implementation, not authority for intended financial policy. Expense allocation, fractional buy-ins, precision and rounding, currency, settlement reversals, historical corrections, and the exact behavior to preserve require product-owner confirmation. Until then, document observed behavior as legacy behavior and treat new financial rules as undecided.

## Getting started

There is no runnable application yet. Start with the requirements and decision log, confirm the unresolved product and security decisions, then follow the phased plan. Do not copy player data, credentials, or environment configuration from the legacy project.
