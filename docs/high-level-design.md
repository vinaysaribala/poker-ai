# High-level design

## Goals and boundaries

Provide a responsive web app and native mobile app over one authorized API and durable domain. Preserve useful legacy workflows while introducing real-time updates and optional AI/CV assistance. The .NET service is the source of truth for profile/game state, financial calculations, and settlement decisions. AI and vision produce proposals, never authoritative ledger values.

## Proposed system context

```mermaid
flowchart LR
  User[Organizer / participant]
  Web[React + Vite + MUI]
  Mobile[React Native + Expo]
  API[ASP.NET Core .NET 10 API<br/>Clean Architecture modular monolith]
  DB[(PostgreSQL<br/>EF Core)]
  Hub[SignalR real-time channel]
  AI[AI orchestration module<br/>Microsoft Foundry + Azure Speech]
  CV[Python FastAPI inference<br/>YOLO / OpenCV / PyTorch]
  Blob[(Consent-controlled<br/>training assets)]
  Ops[Azure managed services<br/>Docker / Terraform / GitHub Actions]

  User --> Web
  User --> Mobile
  Web -->|HTTPS / authenticated API| API
  Mobile -->|HTTPS / authenticated API| API
  Web <-->|authorized game events| Hub
  Mobile <-->|authorized game events| Hub
  API --> DB
  API --> Hub
  API --> AI
  API -->|image or feature request| CV
  CV -->|candidate counts + confidence| API
  CV -. explicit training consent .-> Blob
  Ops -. deploy / observe .-> API
  Ops -. deploy / observe .-> CV
  Ops -. host .-> DB
```

The diagram is conceptual. See [Azure deployment](azure-deployment.md) for TECH-09. Network details, processing locations and tiers require validation.

## Modular monolith boundaries

Keep one deployable ASP.NET Core application initially, with clear internal module boundaries and no direct client-to-database access:

- **Identity and access:** group ownership, roles, configurable approval, invitations and profile claims.
- **Profiles:** profile/contact preferences and consent.
- **Games:** game lifecycle, participants, host, and game settings.
- **Ledger and settlement:** buy-ins, chip returns, expenses, balance calculation, proposals, confirmation, and audit history.
- **Insights:** server-defined statistics and queries.
- **Collaboration:** game subscriptions, authorized realtime events, and resynchronization.
- **AI orchestration:** command interpretation, policy checks, confirmation workflow, and provider adapters.
- **Vision integration:** image request validation, inference adapter, confidence mapping, and review flow.
- **Notifications:** consent-aware delivery adapters and notification records.

Computer vision remains a separate Python service because its runtime, model lifecycle, and compute profile differ from the .NET domain. It must not write directly to PostgreSQL.

## Core architecture decisions

| Decision | Selection or candidate | Status / trade-off |
|---|---|---|
| Client applications | React, TypeScript, Vite, Material UI and TanStack Query | TECH-06 approved for web. React Native later, Expo proposed. |
| Backend shape | .NET 10 modular monolith with Clean Architecture | TECH-01 approved to keep deployment simple while preserving module boundaries |
| Financial authority | .NET domain/application layer; PostgreSQL persistence | TECH-02–04 approved; AI/CV cannot be authoritative |
| CV runtime | Separate Python/FastAPI inference service | Proposed stack; adds service operations and network boundary |
| Identity | Evaluate Microsoft Entra External ID | Owner selected this for evaluation; groups are the approved isolation boundary |
| AI writes | Explicit user confirmation before AI-originated financial writes | Owner-approved baseline |
| Image retention | Transient processing; retained samples require explicit consent | Owner-approved baseline; retention period and deletion details remain open |
| Realtime | Authenticated SignalR subscriptions with resync/versioning | TECH-07 approved, hosted in the API with reliable publication |

## Deployment and quality attributes

- Use HTTPS, least-privilege managed identities, private service networking where justified, and explicit environment separation.
- Keep inference and AI provider failures from corrupting game state; core manual game management should remain available.
- Apply API authorization to every resource and realtime channel.
- Use domain events/outbox or an equivalent reliable publication approach so committed database changes and realtime notifications cannot drift silently.
- Scale API and inference independently; measure before adding distributed systems.

## Major risks and mitigations

- **Accounting regressions** — verify D081–D122 with examples and invariant tests before financial implementation.
- **AI overreach:** use constrained function schemas, authorization, server validation, and confirmation gates.
- **Vision uncertainty:** return confidence and require human review for all results.
- **Cross-client divergence:** keep all financial rules on the server and contract-test both clients.
- **Cloud cost/complexity:** implement a local/container development path and introduce managed services incrementally.
- **Realtime ordering:** version events and provide an authoritative resync endpoint.

## Delivery boundaries

D065–D080 place authenticated web, group access, authorized real-time delivery, invitation email and manual summary generation in MVP. Private first, fresh data, no payment tracking. The diagram includes future clients and adapters. Deploy locally developed increments at milestones. Later offline previews are provisional. Final confirmation always goes through the online API. Android precedes iOS. Automated messaging and AI/CV can be added independently.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
