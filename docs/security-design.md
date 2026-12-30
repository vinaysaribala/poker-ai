# Security and privacy design

## Scope and data classification

Potential data includes account identifiers, player names and contact details, game participation, financial values/settlements, user commands, speech audio/transcripts, camera images, annotations, and model outputs. Classify and minimize each category before implementation. This design is a proposal, not a completed security assessment.

## Identity and authorization

- Evaluate Microsoft Entra External ID for customer-facing identity; identity was selected for evaluation, not yet approved as the final provider.
- Enforce separate poker groups, configurable roles and read-only Player access to all game data within participating games under D148. Apply D126–D129 and the approved linking/recovery policy in D147. Provider capabilities and operational enforcement remain unverified.
- Enforce resource-level authorization in the API and realtime layer. Clients and model-generated arguments are untrusted.
- Record participant removal and its account-targeted access invalidation in the
  same transaction. Realtime delivery clears the affected Player's subscriptions
  and client cache even if no earlier subscription snapshot saw the game; Players
  without access to the game receive no event identifying it or the participant.
- Use least-privilege managed identities between Azure services; separate deployer, runtime, and human operator roles.
- Apply MFA/conditional access for privileged operations as appropriate to the selected identity plan.

## Access and privacy controls

- **Membership (D126–D129, D142).** Apply the [default matrix](decision-register.md#d126--default-group-permissions-q10-a). Organizers manage game entries through finalization and sharing by default. Reserve reopening, archival, restoration, deletion, membership, permissions, settings and ownership for owners by default. Check delegated rights on each action. Require verified account access for recovery and ownership actions. Inactivity grants no succession rights.
- **Sign-in methods (D147).** Require recent account authentication and independent control of the new method for linking; never merge on email. Reject identity collisions, concurrent attempts and replay. Permit unlinking only when the account is freshly authenticated and another verified usable sign-in method remains; stale authentication denies removal and changes neither method. Recovery uses an existing method or restored upstream access, with no manual override. After verified compromise or recovery, revoke application sessions and pending link/recovery requests, notify safe previously verified channels, audit, rate-limit and require fresh sign-in; block link/unlink for 24 hours after recovery. Provider-session revocation is not promised. These are requirements, not implemented controls.
- Invitations expire after seven days and pending membership requests after 14 days. By default verified addressed email grants membership on acceptance. Links and QR require authorized approval. Membership grants no claim to history. For disputes notify the owner, verify identity, require explicit owner approval with reason, revoke the previous link, audit and notify affected accounts.
- **Disclosure (D116, D123–D125).** Enable individual instructions by default. Group viewing and sharing are independently governed from activity and statistics and disabled by default. Require owner enablement, recipient authorization and consent from everyone affected for full summaries. Omit contacts. With missing consent allow at most a permitted generic announcement and secure link without names, amounts or transfers. Authenticate and authorize link access. Offer private manual follow-up for accountless players. Warn on unreachable players without blocking finalization. Record generation or copy only as observed.
- **Leaving (D133).** Deactivate membership, revoke reads and subscriptions immediately, stop notifications and remove future selection. Retain shared history and other memberships. Reentry requires an authorized invitation.
- **Deletion (D134–D136).** List owned groups and offer audited transfer to registered members with explicit acceptance. Warn about active or reopened games becoming frozen. On explicit confirmation archive groups lacking accepted successors as ownerless and read-only with existing visibility. Remove login links, account, contacts, preferences and memberships across groups. Replace historical identifiers with group-specific neutral labels, minimize audit data, review residual identifiers and delete retained training images.
- **Requests (D137–D139).** Download My Data includes only currently authorized personal participation, purchases, returns, expenses, adjustments, instructions, poker results and statistics in CSV with currency and date filters. For accountless players the owner verifies identity and audits individual access, profile correction or personal removal while preserving shared financial history. No group export. Platform staff see operational and aggregate data routinely. Exceptional support or verified privacy access, including ownerless cases, requires reason, scope, expiry and audit. Forbid changing results or granting ownership.

## AUTH-04 local implementation boundary

Ownership transfer is disabled by default and fails closed outside Development.
The synthetic switch is not proof of verified-account access. Acceptance is
recipient-bound and rechecks authorization under the group lock; audit and
realtime invalidations are transactional. Local single-instance eviction is
tested; scale-out revocation, recovery-event handling, safe notifications and
provider controls remain unverified. Inactivity grants no succession.

## AUTH-03 local implementation boundary

The approved local-only invitation slice is disabled by default and cannot be
enabled in Production. It rejects non-`.invalid` email addresses. Initial and
proof secrets use 32 random bytes; only SHA-256 hashes are stored for redemption.
Addresses and queued message payloads use ASP.NET Core Data Protection. Synthetic
captured JSON is intentionally readable by the local developer, not sent through
an external email provider. Never use real player/contact data.

Mailbox proof is separate from the invitation, expires after 15 minutes, and is
bound to the accepting issuer/subject account. An `email` claim alone is never
accepted as address-control evidence or used to merge accounts. Shareable links require manager approval.
AUTH-07 profile claims require separate contact proof and the current owner's
explicit decision. Matching checks the current contact, profile ID, version,
availability and owner version. Membership alone never links history.
The per-account claim limit counts challenge issuances, not matching-dependent
decision rows, even after their state changes.
Local synthetic limits do not establish live provider security or timing
equivalence. Reassignment and sign-in recovery remain separate.
Group locking, reauthorization, expiry/revocation rechecks and atomic writes
protect concurrent consumption and profile claims.

Local technical limits are 20 invitation endpoint requests/actor/minute,
20 creations/group/hour and 20 mailbox challenges/invitation. They do not prove
production anti-abuse controls. The web clears secret form state on account/group
changes, rejects account changes during token acquisition and never auto-redeems
a URL fragment. It persists no invitation secrets in browser storage.

No D147 sign-in-method linking is enabled. Provider delivery, retention and deletion
enforcement, including captured files and protected queues, still require their
own implementation/validation gates. The schedule below remains a requirement,
not evidence that purge is implemented. See [AUTH-03 evidence](progress.md#auth-03-local-only-implementation-evidence).

## Retention schedule · D141

| Data | Application policy |
|---|---|
| Game, settlement, transactions and financial audit | While group active, with periodic review. Keep related records together. |
| Ownerless archived groups | Review after three years before any deletion |
| Expired invitations | 30 days after expiry |
| Diagnostics / security audit | 30 / 90 days respectively |
| Database backups | 14 days |
| AI prompts and voice recordings | No application retention by default |
| Camera images | Transient unless consented for training. Delete at withdrawal or approved deadline, whichever comes first. |

Reapply deletion requirements after restore. Resolve inactive owned groups, training deadlines, provider retention and audit obligations under Q12 before affected use.

## Financial integrity

- Keep all calculations and state transitions server-side and deterministic.
- Require explicit confirmation before AI-originated financial writes.
- Use idempotency, concurrency/version checks, transaction boundaries, and an audit history for financial mutations.
- Do not allow AI/CV to write directly to the database. Vision output requires user review.
- Define approval and correction processes for settled games; do not silently delete or overwrite financial history.

## AI threats and controls

Threats include prompt injection, data exfiltration, unauthorized function calls, ambiguous speech, replayed confirmations, model/provider compromise, and sensitive data in logs.

Controls: tool allowlists; typed schemas; server-derived user identity; per-resource authorization; grounding in authorized data; bounded context; schema validation; exact preview binding; confirmation expiry/version; rate limits; provider timeouts; output filtering; and minimal, redacted telemetry. Test refusal, ambiguity, malicious inputs, and provider failures.

## Computer-vision and media controls

- Request camera permission only for an explained user action.
- Process images transiently by default; retain only samples with explicit purpose-specific consent.
- Link retained samples to consent, retention deadline, access controls, and deletion flow; assess whether deletion requires model retraining.
- Strip unnecessary EXIF/location metadata; encrypt transfers/storage; restrict access to training assets.
- Reject oversized or malformed uploads; scan/validate file types; isolate inference; do not log raw images.

## Application and infrastructure controls

- HTTPS/TLS, secure cookies/token storage, CSRF defenses where applicable, restrictive CORS/CSP, input validation, output encoding, and dependency/container scanning.
- PostgreSQL network isolation, least-privilege roles, encrypted backups, reviewed migrations, and secretless managed identity where supported.
- Protect Terraform state and CI/CD identities; require reviews and environment approvals for production changes.
- Use threat modeling (STRIDE or equivalent) for API, realtime, AI, image upload, data storage, and deployment boundaries.
- Establish vulnerability response, incident communications, backup restore, and breach/data-subject request procedures.

## Privacy and logging

- Establish lawful basis/consent language, retention schedule, deletion/export process, and data residency with appropriate review.
- Avoid logging full contact details, account tokens, game financial payloads, audio, images, or full prompts by default.
- Use correlation ids and minimal structured events; restrict and time-limit diagnostic access.
- Separate operational telemetry from product analytics and training data.

## Security acceptance criteria

- Every protected API route and realtime subscription has positive and negative authorization tests.
- No client-side or model-provided identity can access another user's game.
- AI cannot execute an unconfirmed or stale financial proposal.
- Secret scanning finds no committed secrets; runtime credentials use approved managed identities/secret store.
- Retained media is consent-linked and deletable; default inference leaves no retained image.
- Backup restore, security incident escalation, and deployment rollback procedures are exercised before production.

## Enforcement by release

MVP sign-in methods are passwordless email codes, Google and personal Microsoft accounts (D073, D146); work/school federation is deferred. Verify issuer, audience and stable subject. Proposed controls include short-lived, rate-limited codes, single-use claim tokens, revocable invitations and audited account recovery. A group link or QR code grants no automatic claim over an existing profile.

Scope every action to effective membership, role, game, profile and entry mode. Test full participating-game reads and denied Player writes across API and live sessions. Keep independent restrictions on charts, exports and sharing. At approval, recheck that the verified email or mobile number still matches the profile, the claim is pending, the profile is available and the approver owns the group. Invalidate pending proof if its contact changes. Keep mobile proof specific to the claim and separate from login and recovery. Bind the claim to the authenticated account and group. Commit membership, profile link and audit atomically. Remove revoked subscriptions promptly. Recheck approval authority before committing a player request. Require registered recipient acceptance and preserve exactly one owner during transfer.

D032–D037 and D072 require recipient-specific consent and visibility checks before composing manual summaries. Apply D123–D125 before generating any shareable content. Separate invitation email from settlement automation. Later offline caches, training images, microphone data and provider delivery each need independent retention and revocation tests.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
