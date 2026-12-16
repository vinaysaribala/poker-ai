# Security and privacy design

## Scope and data classification

Potential data includes account identifiers, player names and contact details, game participation, financial values/settlements, user commands, speech audio/transcripts, camera images, annotations, and model outputs. Classify and minimize each category before implementation. This design is a proposal, not a completed security assessment.

## Identity and authorization

- Evaluate Microsoft Entra External ID for customer-facing identity; identity was selected for evaluation, not yet approved as the final provider.
- Enforce separate poker groups, configurable roles and own-only player access by default. Resolve detailed permissions and recovery under Q10.
- Enforce resource-level authorization in the API and realtime layer. Clients and model-generated arguments are untrusted.
- Use least-privilege managed identities between Azure services; separate deployer, runtime, and human operator roles.
- Apply MFA/conditional access for privileged operations as appropriate to the selected identity plan.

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

MVP sign-in methods are passwordless email codes, Google and Microsoft (D073). Verify issuer, audience and stable subject. Proposed controls include short-lived, rate-limited codes, single-use claim tokens, revocable invitations and audited account recovery. A group link or QR code grants no automatic claim over an existing profile.

Scope every action to effective membership, role, game, profile and entry mode. Test own-only defaults across API, charts, exports, sharing and live sessions. Remove revoked subscriptions promptly. Recheck approval authority before committing a player request. Require registered recipient acceptance and preserve exactly one owner during transfer.

D032–D037 and D072 require recipient-specific consent and visibility checks before composing manual summaries. Do not expose a group summary beyond approved access while Q09 is open. Separate invitation email from settlement automation. Later offline caches, training images, microphone data and provider delivery each need independent retention and revocation tests.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
