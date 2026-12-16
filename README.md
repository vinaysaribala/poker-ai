# Poker AI

Poker AI is a planned, modern poker-night management product. It aims to retain the useful profile, game, buy-in, return, balance, settlement, and statistics workflows of the legacy Poker Buddy application while adding real-time web/mobile clients, natural-language commands, voice, and camera-assisted chip recognition.

> **Project status:** Documentation and architecture definition. Application code, cloud resources, and deployment pipelines have not been created.

## Approved scope

Start with a private, online responsive web application. Include authentication, groups, permissions, real-time updates, accounting, settlement instructions, manual sharing and poker-only statistics. Begin with fresh data. Payment tracking is deferred. Offline synchronization, native clients (Android before iOS), AI, voice, automated messaging and vision follow later.

- [80 approved decisions](docs/decision-register.md)
- [Remaining policy and implementation questions](docs/open-questions.md)

## Proposed technology direction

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

## Getting started

Read the decision register and requirements first. Resolve the relevant open questions and approve phase acceptance examples before implementation. The legacy analysis documents observed behavior only. Do not copy legacy data or credentials.
