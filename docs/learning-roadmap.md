# Learning roadmap

The project is intended as a guided learning journey. Each stage should produce a working vertical slice and a short explanation of the engineering trade-offs. Keep a learning journal with questions and decisions; do not use real player data in exercises.

Follow [the release plan](../PLANS.md) for sequencing. Start local React and .NET slices together, use Terraform and GitHub Actions at major milestones, and measure spend. Complete group permissions, manual settlement sharing and realtime authorization before launching the online MVP. In a dedicated later offline exercise, demonstrate replay, conflict resolution and blocked offline finalization.

## Stage 0 - Domain discovery and architecture

**Learn:** requirements analysis, domain modeling, event/state diagrams, Clean Architecture, threat modeling, and requirements traceability.

**Practice:** convert legacy workflows into approved examples; distinguish observation from policy; draw context/container/sequence diagrams.

**Evidence:** approved glossary, financial examples, decision log, acceptance criteria.

## Stage 1 - .NET and PostgreSQL

**Learn:** C#/.NET 10, ASP.NET Core, dependency injection, EF Core, PostgreSQL, migrations, transactions, decimal arithmetic, and automated tests.

**Practice:** implement one profile/game vertical slice, then independently test an approved balance/settlement rule.

**Evidence:** API contract, migration, domain tests, integration tests, and a documented invariant.

## Stage 2 - React and web UX

**Learn:** TypeScript, React state, Vite, Material UI, forms, routing, accessibility, API clients, and component testing.

**Practice:** build a read-only game view, then a validated command flow with server-calculated totals.

**Evidence:** responsive accessible web journey and contract-compatible API client.

## Stage 3 - Realtime systems for MVP

**Learn:** SignalR, event delivery, reconnects, authorization, concurrency, idempotency, and eventual consistency.

**Practice:** live participant updates with version detection and authoritative resync.

**Evidence:** integration tests for concurrent edits, reconnects, duplicates, and access denial.

## Later — React Native and Expo (Android then iOS)

**Learn:** React Native components, Expo workflows, navigation, permissions, secure token handling, device testing, and platform differences.

**Practice:** reproduce a core game-management journey on iOS/Android without duplicating domain math.

**Evidence:** device-tested native build, accessibility review, and explicit camera permission UX.

## Later — Generative AI then speech

**Learn:** Microsoft Foundry, structured output/function calling, grounding, prompt injection defenses, evaluation, Azure Speech, and cost/latency monitoring.

**Practice:** start with read-only natural-language queries, then produce a human-confirmed financial preview.

**Evidence:** evaluation set, safe tool allowlist, confirmation binding, and documented failure behavior.

## Later — Computer vision

**Learn:** image capture, OpenCV, object detection, YOLO, PyTorch, annotation quality, train/validation/test splits, and model metrics.

**Practice:** classify/count a small approved chip set and expose uncertainty through FastAPI.

**Evidence:** consent-aware dataset card, reproducible training run, per-class metrics, and manual-review flow.

## Across milestones — Azure and Terraform, then MLOps during training

**Learn:** Azure managed identity/networking, Key Vault, PostgreSQL operations, containers, Terraform state, GitHub Actions OIDC, observability, model registry, and staged rollout.

**Practice:** deploy isolated non-production environments and safely promote or roll back an API/model version.

**Evidence:** reviewed Terraform plan, least-privilege pipeline, restore drill, monitoring/runbook, and model rollback.

## Mentorship approach

- Prefer one end-to-end concept at a time; explain why a boundary exists before introducing a framework.
- For each decision, compare at least one simpler alternative and state operational cost.
- Use synthetic fixtures and encourage the learner to write the first financial example/test.
- Review code and diagrams together, explain failures without hiding them, and connect implementation back to acceptance criteria.
- Avoid introducing microservices, Kubernetes, or extra platforms unless a measured requirement justifies them.

## Learning evidence

At each major milestone document the tested workflow, a simpler alternative, one failure and recovery, Azure cost measurements and unresolved questions. Native clients, offline entry, AI, voice and ML follow the online web release.

## Baseline constraints

D142 sets the initial practice sequence. Start with Docker Compose, xUnit and PostgreSQL transactions. Generate TypeScript contracts from OpenAPI, build a React form with Vite, Material UI and TanStack Query, then test with Vitest and Playwright. Demonstrate a lost connection and authorized SignalR recovery. At the cloud milestone rehearse Terraform review, GitHub Actions OIDC, monitoring and restore within the approved spending process. Later practice agent tool authorization before voice, then Python vision and consent-aware MLOps. Q14–Q18 remain release gates.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
