# Product requirements

## Status and conventions

These are proposed requirements based on the stated objective and read-only legacy analysis. Financial policy remains unapproved until the owner resolves the questions below. Use **MUST** for a target requirement after approval; before approval, treat each as a candidate.

## Actors

- **Organizer:** creates and manages profiles and games, records participant activity, reviews balances, and confirms settlement.
- **Participant:** is represented in a game; may receive a shared game view or notification if access is granted.
- **Administrator/support operator:** manages service health and approved operational tasks; must not receive unnecessary access to financial/contact data.
- **AI assistant:** interprets natural language and may query or propose actions only within authenticated user permissions.
- **Vision service:** estimates chip denominations/counts from a user-captured image; its output is advisory until reviewed.

## Functional requirements

### Profiles and access

- **FR-01:** Users can create, view, update, and (subject to reference/history policy) archive profiles.
- **FR-02:** Store only approved contact and consent fields; allow consent and notification preferences to be changed.
- **FR-03:** Authenticate users and authorize access to their games/profiles. The identity provider and ownership model require approval.

### Games and accounting

- **FR-04:** Create and edit games with date, approved buy-in settings, participants, host, and approved expense configuration.
- **FR-05:** Record buy-ins, chip returns, and expense contributions as validated domain operations; show derived player and game totals with units.
- **FR-06:** Calculate balances with a single, versioned, deterministic server-side ruleset. The UI and AI must not calculate authoritative settlement amounts.
- **FR-07:** Provide automatic settlement proposals and custom/manual settlement entries. Clearly explain transfers and show who pays whom, amount, and currency.
- **FR-08:** Require explicit user review/confirmation before finalizing a settlement. Preserve a traceable history of changes.
- **FR-09:** Prevent or explicitly handle invalid entries, duplicate commands, stale edits, and inconsistent totals.
- **FR-10:** Support game lifecycle state and corrections according to an approved policy; do not assume settled data is immutable or freely editable.

### Statistics, collaboration, and notifications

- **FR-11:** Provide per-player and aggregate statistics with filters and definitions visible to users.
- **FR-12:** Deliver authorized real-time game changes and recover from reconnects without silently dropping updates.
- **FR-13:** Provide notifications only through approved channels and consent; do not rely on carrier email-to-SMS gateways as a durable delivery service.

### AI and computer vision

- **FR-14:** Accept typed commands and optional voice input; present interpreted intent, target game/player, and values for review.
- **FR-15:** Use server-authorized function calling for a narrow allowlist of domain operations. AI responses cannot bypass normal validation.
- **FR-16:** Require explicit confirmation for every AI-originated financial mutation. Support cancellation and clarify ambiguous commands rather than guessing.
- **FR-17:** Recognize configured chip denominations/counts from camera input and display confidence/uncertainty. Require review before recording results.
- **FR-18:** Support custom training, model evaluation, versioning, controlled rollout, rollback, and consent-aware data governance.

## Cross-cutting requirements

- **NFR-01 Security:** enforce authentication/authorization on API and real-time channels; protect secrets, personal data, and financial records.
- **NFR-02 Correctness:** use decimal/fixed-point money values and explicit units; enforce invariants and concurrency protections at the server.
- **NFR-03 Privacy:** minimize collection and retention. Camera images are transient by default; retain only explicitly consented training samples under a defined retention/deletion policy.
- **NFR-04 Reliability:** make writes durable and observable; define backup, restore, and service recovery objectives before production.
- **NFR-05 Accessibility:** target WCAG 2.2 AA for web and equivalent accessible semantics on native clients.
- **NFR-06 Performance:** establish measured targets for normal API requests, realtime propagation, speech/AI response, and image inference before launch.
- **NFR-07 Portability:** use containers for API and ML workloads and Terraform for repeatable Azure environments; avoid cloud-specific coupling where it adds no value.
- **NFR-08 Auditability:** record actor, operation, target, time, and correlation/version data for financial state changes without logging secrets or unnecessary personal content.

## Acceptance criteria candidates

1. For every approved financial example, API results are deterministic and the sum of participant net balances equals zero within the approved precision policy.
2. An invalid, unauthorized, stale, or duplicate write is rejected with a stable error and no partial financial mutation.
3. A user can inspect a settlement proposal, understand every transfer, confirm or cancel it, and later view its audit history.
4. Web and mobile clients present the same server-calculated balances and settlement state.
5. Realtime subscribers receive only authorized game updates and can resynchronize after reconnect.
6. AI ambiguity results in a clarification request; AI cannot finalize a financial write without explicit confirmation.
7. Vision output includes denomination/count candidates and confidence; below the approved threshold it is flagged for manual review and does not update the ledger.
8. A user can delete or revoke consent for retained training material according to the approved retention policy.
9. Each release phase has unit, integration, end-to-end, security, accessibility, and operational evidence appropriate to its scope.

## Decisions requiring approval

- Accounting rules and source of truth: expense allocation, participant eligibility, host treatment, fractional quantities, precision, rounding, currency, settlement objective, manual transfer interaction, corrections, deletion, and historical imports.
- Identity: evaluate Microsoft Entra External ID; decide account type, household/game ownership, invitations, participant access, and account recovery.
- Offline mode: read-only cache versus queued writes and conflict resolution.
- Notifications: channels, consent language, delivery provider, and data retention.
- AI scope: supported commands, confirmation UX, voice privacy, transcript retention, and supported locales.
- Vision scope: chip sets/denominations, capture conditions, confidence thresholds, consent, data retention, and training ownership.
- Release scope: web and native launch order, supported browsers/devices, regions, service-level expectations, and cost envelope.
