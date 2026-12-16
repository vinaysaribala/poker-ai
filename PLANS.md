# Implementation plan

This roadmap is a proposal. Each phase has a gate; phase completion does not imply that later features or cloud resources are approved. Do not begin application implementation until the open product, accounting, identity, and retention decisions in the design docs are resolved or explicitly deferred.

## Phase 0 - Product and domain discovery

- Confirm target users, session/household ownership, supported currencies, buy-in/expense accounting, rounding, settlement edits, and historical correction rules.
- Approve requirements, data classifications, identity approach, retention, and initial release scope.
- Use sanitized examples only.
- **Exit gate:** each financial rule has an owner-approved example and expected result; unresolved questions are explicitly deferred.

## Phase 1 - Backend and durable domain

- Establish .NET 10 Clean Architecture modular monolith and PostgreSQL/EF Core migrations.
- Implement profile, game, participant, buy-in/return, expense, and settlement use cases as deterministic domain operations.
- Add authorization, auditing, concurrency, idempotency, and reconciliation tests before client integration.
- **Exit gate:** approved financial examples pass repeatable tests; records remain consistent after restart and concurrent updates are rejected or reconciled safely.

## Phase 2 - Responsive web application

- Build React/TypeScript/Vite/MUI workflows for profiles, games, player balances, settlements, and statistics.
- Deliver accessible responsive layouts and clear confirmation/error states.
- **Exit gate:** all accepted MVP user journeys meet requirements on supported desktop and mobile browsers.

## Phase 3 - Native mobile application

- Build Expo/React Native client for the same authenticated API and approved core workflows.
- Define offline behavior and conflict resolution before enabling offline writes.
- **Exit gate:** critical workflows, permissions, accessibility, and update behavior pass supported iOS/Android device testing.

## Phase 4 - Real-time collaboration

- Add authorized game-room subscriptions and versioned updates, with reconnect/resync behavior.
- **Exit gate:** concurrent changes, disconnections, duplicate messages, and unauthorized subscriptions are covered by integration tests.

## Phase 5 - AI text and voice assistance

- Add Microsoft Foundry orchestration and Azure Speech transcription/synthesis as optional adapters.
- Start with read-only queries and action proposals; require a human confirmation for every AI-originated financial write.
- **Exit gate:** evaluation set meets agreed intent/slot, refusal, grounding, latency, and safety thresholds; all tool calls pass server authorization and domain validation.

## Phase 6 - Chip recognition and custom model training

- Build a consent-aware data and labeling workflow, YOLO training/evaluation pipeline, and isolated FastAPI inference service.
- Keep low-confidence output advisory and require review before ledger writes.
- **Exit gate:** model meets agreed per-denomination precision/recall and calibration targets on representative held-out conditions; privacy and rollback tests pass.

## Phase 7 - Production operations and MLOps

- Define Azure environments, Terraform modules, deployment approvals, monitoring, backups, restore drills, and model promotion.
- **Exit gate:** recovery objectives, security controls, deployment rollback, cost limits, and operational ownership are approved and demonstrated.

## Cross-phase quality gates

- No unapproved financial behavior or unreviewed AI writes.
- No personal data in test fixtures, logs, sample prompts, or training assets without approved consent.
- API contracts, migrations, tests, threat model, accessibility, telemetry, and learning notes updated with each release.
