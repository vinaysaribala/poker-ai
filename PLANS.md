# Implementation plan

[Approved scope](docs/decision-register.md) governs these proposed engineering milestones. See [open decisions](docs/open-questions.md). No implementation or resource creation has been authorized by this plan.

## Phase 0 — Policy and examples

Review and approve the [worked examples](docs/testing-strategy.md) against D081–D142 before implementing affected workflows. Apply the [approved permissions and privacy boundaries](docs/security-design.md). Resolve remaining questions before implementing each affected policy.

## Phase 1 — First online web workflow

Build a local authenticated React and .NET workflow with PostgreSQL, group isolation, profiles and immediate games. Evaluate each approved sign-in method. Introduce CI, Docker, Terraform and GitHub Actions early. At each major milestone use reviewed incremental Azure deployments and record cost, health and rollback evidence (D067–D068).

## Phase 2 — Online web MVP

- Complete FR-01–FR-13, FR-19–FR-22 and the MVP portions of FR-25–FR-26. Include secure profile linking, accepted ownership transfer, personal CSV export, account deletion and retention controls.
- Include role controls, email/link/QR invitations, approval flows, real-time resync, reversals, settlements, revised manual summaries, history and poker statistics.
- Verify financial fixtures, conflicting transactions, cross-group denial, consent boundaries, accessible mobile browsers, restore and rollback before release.
- Exclude legacy imports, payment tracking, automatic settlement delivery, offline operation, AI, vision and native clients.

## Later milestones

Proposed order below. D066 fixes web before Android before iOS. Other sequencing is open.

1. Dedicated offline milestone (FR-23). Test conflict review and server-only final confirmation.
2. Android then iOS. Contract, device, accessibility, secure storage and permission tests gate each platform.
3. AI text then voice (FR-14–FR-16). Require evaluation evidence, correct confirmation method and provider failure isolation.
4. Vision and training (FR-17–FR-18). Benchmark supported captures, consent deletion, promotion and rollback.
5. Incremental messaging and scheduling (FR-24). Validate provider capabilities, consent, manual fallback and invitation boundaries. Keep payment tracking separately deferred.

## Cross-phase quality gates

- No unapproved financial behavior or unreviewed AI writes.
- No personal data in test fixtures, logs, sample prompts, or training assets without approved consent.
- API contracts, migrations, tests, threat model, accessibility, telemetry, and learning notes updated with each release.
