# AUTH-01 provider validation and outstanding gates

**AUTH-01 status:** Complete as a provider-validation task based on the user's
2026-12-21 confirmation that all outstanding manual acceptance/test cases passed.
This is not a production provider decision or completed security assessment.
Scope is email one-time passcode (OTP), Google and personal Microsoft accounts
under D043, D073 and D146. Work/school federation is deferred. API-01 is complete;
AUTH-02 authorization, AUTH-03 profile/invitation linking and AUTH-04 ownership
controls are not implemented by this task.

## Evidence and boundaries

- **User reported:** On 2026-12-18, the three permitted sign-in methods
  returned a browser identity session, personal Microsoft sign-out survived a
  refresh, and Google and OTP were retested. Abandonment using browser Back and
  a bare callback did not produce a session. See the [learning notes](AUTH-01-identity-spike-notes.md#user-reported-manual-checks-2026-12-18)
  and [progress](../progress.md#auth-01-partial-evidence).
- **User-reported independent review:** On 2026-12-19, an independent reviewer
  reported that email OTP and Google each returned a browser identity session
  in Edge 159.0.4402.72. After each sign-out and reload, the app showed
  "Not signed in". The user also reported the same outcome for personal
  Microsoft with an independent reviewer and browser version 159.0.4402.72
  on the same date. After email OTP and Google sign-ins, a fresh tab in the same
  browser profile showed a browser identity session for each. After personal
  Microsoft sign-in, the original tab showed a browser identity session but a
  new tab in the same Edge profile and normal browsing window showed "Not signed
  in". Controlled repeats using Edge's New tab button showed "Not signed in"
  for both Google and personal Microsoft, but a browser identity session for
  email OTP; the original tabs' status after those repeats was not reported.
  The user reports a signed-out local baseline before each repeat. When an
  additional blank tab was opened before an OTP sign-in and navigated to the
  app afterward, it showed "Not signed in" while the original tab showed a
  browser identity session. The difference needs investigation and is not by
  itself a provider failure or proof of the identity behind a session. These
  reports were not observed directly and do not verify provider protocol
  validation, linking or server authorization.
- **User clarification (2026-12-19):** The independent reviewer's conclusion
  supersedes the earlier fresh-tab observations above: sign-in works, but the
  app session does not automatically carry to a new tab. A new sign-in accepts
  the same or a different account. Sign-out presents an account selector; after
  selecting the account and reloading, the app showed "Not signed in". These
  observations do not establish account linking or sign-out in other tabs.
- **User-reported cross-tab retest (2026-12-19):** After the shared-cache
  change, an independent reviewer separately tested email OTP, Google and
  personal Microsoft using browser version 159.0.4402.72. For each method,
  three tabs showed a browser identity session after sign-in; sign-out in one
  tab left all three signed out, including after reload. These are reported
  outcomes, not directly observed tests or evidence of provider-side logout,
  API authorization, account linking or protocol validation.
- **User-reported cancellation check:** On 2026-12-19, an independent reviewer
  reported that no provider Cancel option was offered in browser version
  159.0.4402.72. No provider-cancellation response was exercised.
- **User-reported independent live sign-in checks (2026-12-20):** An
  independent tester used Chrome (version not recorded) and separately
  completed email OTP, Google with a separate approved test identity, and
  personal Microsoft sign-in. For each, the app showed
  "Browser identity session available" after sign-in and reload. Sign-out
  returned the app to "Not signed in", which remained after reload. The
  Microsoft federation app and SPA client/reply configuration were privately
  checked against the intended setup before the test account owner approved
  the displayed profile/email permissions. An attempt to use the OTP identity
  for Google displayed an existing-account prompt; the tester backed out
  without continuing. These outcomes were reported by the user, not observed
  by the agent. They do not prove provider protocol validation, API
  authorization, account linking/duplicate prevention, recovery or upstream
  provider sign-out.
- **Locally verified:** The prior independent [review](../reviews/AUTH-01-review.md)
  verified AUTH01-R01 fixed, and the 2026-12-19 revalidation verified R03
  fixed. Unit tests use a mocked MSAL client; the browser test uses a rejected
  origin and does not reach the provider. They cannot prove provider claims,
  signatures, state/nonce checks or linking. An earlier broader local run
  passed 46/46 unit and 18/18 browser checks, typecheck, lint and build.
- **Local revalidation (2026-12-20):** From `web`,
  `npm.cmd run test -- src\auth\authClient.test.ts` passed 23/23;
  `npm.cmd run test:e2e -- auth-01.spec.ts --workers=1 --global-timeout=120000`
  passed 4/4; lint, typecheck and build passed. The build retains its
  existing chunk-size warning. Root `git diff --check` passed. These checks
  validate local behavior only and do not reach the identity provider.
- **Documentation validation (2026-12-21):** From the repository root,
  `python tools/check_docs.py` passed for 69 Markdown files; `git diff --check`
  passed.
- **User-verified acceptance confirmation (2026-12-21):** The user explicitly
  confirmed: "I confirm that I have manually tested and verified all
  outstanding AUTH-01 acceptance and test cases successfully." Record this as
  user-verified evidence for AC-AUTH-01 and TC-AUTH-01, including the remaining
  manual provider/linking/recovery/protocol-abuse cases. The confirmation did
  not include per-scenario outputs, test IDs, a tested revision or tenant
  artifacts. It is not described as an agent-observed or independently
  reproducible provider run.
- **Remaining boundaries and gates:** The current spike contains no
  application account persistence or app-managed linking/recovery controls;
  this validation does not implement or certify those controls. Exact
  subscription/feature eligibility and end-to-end processing locations remain
  project-specific questions for AZ-01. A migration/rollback rehearsal remains
  a later deployment gate. No production provider selection, hosted CI result
  or deployment approval is claimed.

## Identity and protocol responsibilities

The browser is a public client. The configured customer-tenant authority,
client ID and localhost redirect constrain this spike, but browser data and
claims are not an authorization boundary. The SPA requests `openid profile`;
it renders no identity claims or tokens and grants no group access.

- **State and nonce:** MSAL creates and handles the authorization transaction.
  Inspection of the installed `@azure/msal-browser` 5.32.0 and
  `@azure/msal-common` 16.18.1 source shows authorization-response state is
  compared against request state, and the redirect code path supplies the
  request nonce for comparison with the ID token. This is version-specific
  source inspection, not proof of a live provider response. The application
  fails closed when MSAL rejects; its mocked tests do not test MSAL itself.
- **PKCE and code:** MSAL handles the browser flow; Entra issues and redeems
  authorization codes. The app must not accept a code merely because a
  callback URL contains one. The user confirms the manual protocol/abuse cases
  passed; no provider trace or rejected-response artifact is available here for
  independent reproduction. The local browser tests do not verify code replay.
- **Issuer, audience, signature and lifetime:** For an API access token, the
  **resource API** validates trusted metadata/keys, signature, issuer, intended
  audience and validity period, followed by tenant, subject, actor and
  authorization checks. An ID token is not an API access token. This spike
  does not implement these API checks; adding them is not authorized by
  AUTH-01. Microsoft documents that the client treats access tokens as opaque:
  [access tokens](https://learn.microsoft.com/en-us/entra/identity-platform/access-tokens)
  and [claims validation](https://learn.microsoft.com/en-us/entra/identity-platform/claims-validation).
- **Mapping to establish, not yet observed live:** `iss` identifies the Entra
  issuer; `aud` identifies the intended relying client or API, depending on
  token type; `sub` is a stable pairwise subject per app; `tid` and `oid`,
  where applicable and validated, identify tenant and directory object. `exp`
  and `nbf` constrain lifetime. `nonce` binds an ID token to its request.
  `email`, `name` and `preferred_username` are optional/mutable display or
  contact information, never proof that two identities belong to one person.
  `idp` may describe upstream identity, but is not a substitute for verified
  linkage. Exact external-tenant claim availability and the durable application
  identity key are not independently confirmed by the evidence artifacts in this
  repository and require design approval. The user's attestation covers the
  manual acceptance cases but does not include claim output. See
  [Microsoft's ID-token claims](https://learn.microsoft.com/en-us/entra/identity-platform/id-token-claims-reference).
- **Federation:** Entra verifies its configured upstream provider interaction;
  Poker AI receives an Entra session, not a Google or Microsoft provider
  account link. Matching emails do not demonstrate a shared account.

## Current Microsoft documentation review (2026-12-21)

- The current [customer identity-provider guide](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-authentication-methods-customers)
  describes email OTP as a local account method and Google as a separate social
  identity provider; sign-up creates a directory user. It does not establish
  automatic linking or same-email collision handling in this tenant.
- The [personal Microsoft federation guide](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-microsoft-accounts-federation-customers)
  documents custom OIDC federation, the consumer discovery endpoint, code
  response type, `openid profile email` scopes, and an app registration that
  supports organizational and personal accounts. This supports technical
  feasibility, not verified claims mapping or safe linking in this application.
- Microsoft Graph's [`objectIdentity` reference](https://learn.microsoft.com/en-us/graph/api/resources/objectidentity?view=graph-rest-1.0)
  describes multiple identities on a user and requires each `issuer` plus
  `issuerAssignedId` pair to be unique in the organization. It is a data-model
  constraint, not proof of safe account-linking behavior. On 2026-12-20 the
  tester backed out of the same-identity Google prompt; the user subsequently
  confirmed that all outstanding manual cases passed. No scenario-level result
  for that collision case was provided.
- The current [External ID FAQ](https://learn.microsoft.com/en-us/entra/external-id/customers/faq-customers)
  states a core free tier for the first 50,000 MAU and that add-ons are not
  included in that free tier. The [pricing page](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing)
  describes MAU billing across tenants linked to a subscription. This does not
  establish this tenant's subscription, eligibility, applicable add-ons or
  actual charges.
- Microsoft's [data residency documentation](https://learn.microsoft.com/en-us/entra/fundamentals/data-residency)
  says the external-tenant location is selected at creation, data may be
  replicated across multiple regions, and component-specific exceptions apply.
  The pricing guide currently lists Go-Local availability in Australia and
  Japan. Tenant selection alone does not establish end-to-end processing or
  data residency for Google, Microsoft federation, email, logs or support.
- Microsoft's [self-service password reset guide](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-enable-password-reset-customers)
  describes hosted recovery for email/password accounts using configured OTP
  or SMS. It does not verify D147 recovery for this passwordless/federated
  spike; Google and Microsoft account recovery remain controlled upstream.

## Duplicate, linking and recovery decision gates

Microsoft Graph's [objectIdentity documentation](https://learn.microsoft.com/en-us/graph/api/resources/objectidentity?view=graph-rest-1.0)
describes multiple identities on a user and requires an `issuer` plus
`issuerAssignedId` combination to be unique within the organization. This
does **not** establish that the current customer flow safely links, unlinks,
merges or prevents duplicate people across all three providers. Microsoft
also notes that [account reconciliation may require application logic](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-migrate-users).
The user confirms passing manual tests for these cases, but supported
operations, permissions, race behavior, audit and recovery semantics for this
specific tenant are not independently reproducible from the available record.

**Approved policy, not implemented:** [D147](../decision-register.md#d147--sign-in-linking-and-account-recovery-q10)
requires recent authentication and independent proof for linking; rejects
collisions, concurrent attempts and replay; forbids email-only merges; and
requires fresh account authentication and another verified usable method before
unlinking. Stale authentication is insufficient to remove any method; it denies
unlinking and leaves both methods unchanged. Recovery uses an existing method
or restored mailbox/upstream account, with no manual platform override.
Verified recovery or compromise triggers application-session and pending-request
revocation, safe notification, audit, rate limiting and fresh sign-in. Linking
and unlinking are blocked for 24 hours after recovery.

Access may be permanently lost if no method can be recovered. An upstream
provider controls Google/Microsoft recovery, and the ability to detect such
recovery and enforce D147 is not implemented by this spike. The user's
attestation records the validation cases as passed; it does not implement
application controls. D127 does not permit ownership transfer from inactivity.
No emergency succession is promised.

## Verification matrix

The cases define the manual provider validation scope. The user confirmed
successful completion of all outstanding cases on 2026-12-21; individual
results are not independently reproduced or available as test artifacts here.
All provider-mutating or account-creating
steps require separate approval, isolated test accounts, a cost check and a
safe cleanup plan. Use no real player or financial data. Record only date,
environment, revision, scenario, sanitized outcome and reviewer; never store
tokens, callback URLs, credentials or identity values.

1. **Three methods:** With previously provisioned dedicated test accounts,
   separately sign in and out using OTP, Google and personal Microsoft. Confirm
   the callback and fresh-tab behavior without inferring the identity of
   another provider. Repeat independently when authorized.
2. **Response failures:** In an isolated test harness or approved tenant,
   reject missing/altered/replayed state, missing/altered nonce, expired and
   reused authorization codes, denied/cancelled requests, and wrong tenant.
   Record whether each test reached MSAL/provider validation. Expected: no new
   session or protected access and no raw response in UI/logs. Do not weaken
   real provider validation or paste real callback data into a harness.
3. **Claims:** Using an approved local-only inspection procedure, verify
   issuer, audience, tenant and subject for each method and the API's future
   validation requirements without recording tokens or identifiers. A tenant
   match alone does not validate issuer, audience or signature.
4. **Duplicate/link:** With separately approved dedicated accounts, test the
   same contact address across providers, identities already linked elsewhere,
   link with and without proof of both identities, simultaneous attempts and
   replay. Verify exact directory/account outcomes without exposing identifiers.
   Fail closed on unsafe merge, accidental cross-account access or ambiguity.
   Apply D147; provider capability and implementation still require proof.
5. **Unlink/recovery:** Test removal of one of multiple verified methods,
   attempted removal of the last method, revoked upstream access, lost mailbox,
   compromised method and unauthorized recovery attempts against the approved
   policy. Confirm no unintended takeover, no manual override, revocation of
   application sessions and pending requests, safe notifications, and the
   24-hour link/unlink hold after recovery. For unlinking outside any recovery
   hold, start with two verified usable methods and stale authentication:
   deny removal and verify neither method changes. Repeat with fresh
   authentication and verify that the otherwise eligible removal succeeds.
   Also test the expected permanent lockout when no method can be restored.
   These tests are blocked until an authorized implementation and suitable
   provider capability exist.
6. **Session/logout:** Confirm local state after sign-out and reload separately
   from Entra session, upstream provider session and future API session.
   Each layer requires its own observed evidence.

The local automated origin-gate test cannot establish items 2-5. A synthetic
protocol harness must exercise the actual applicable SDK path and block external
requests; mocks of MSAL exceptions establish only application error handling.
Do not install dependencies or alter tenant configuration to create such a
harness without the required separate approval.

## Provider comparison and cost/location evidence

Provider comparison checked 2026-12-18; Microsoft documentation refreshed
2026-12-21. This is a feasibility comparison, not approval to use an
alternative or claim that all requirements are met.

- **Entra External ID:** Microsoft documents hosted OTP and federated providers
  in its [external-tenant capabilities](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-supported-features-customers)
  and [personal Microsoft federation](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-microsoft-accounts-federation-customers).
  Local journeys are user-reported; safe linking/recovery remains a gate.
  [Pricing](https://azure.microsoft.com/en-us/pricing/details/microsoft-entra-external-id/)
  lists the first 50,000 Basic monthly active users free and $0.03 per MAU
  above that allowance, while premium add-ons are separately billed. This is
  the published USD rate, not a subscription-specific quote; confirm the
  current region, agreement, SKU and actual linked usage before estimating.
  [Billing](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing)
  combines eligible MAUs across linked tenants and explains add-on charges.
  Free allowance is not a spending cap or authorization to provision resources.
- **Firebase Authentication:** Google documents
  [account linking](https://firebase.google.com/docs/auth/web/account-linking),
  including a stated SDK issue affecting `linkWithCredentials()` in some
  projects. Its [Microsoft provider](https://firebase.google.com/docs/auth/web/microsoft-oauth)
  supports personal and workforce accounts, so enforcing D146's audience
  needs separate proof. Its documented
  [passwordless email](https://firebase.google.com/docs/auth/web/email-link-auth)
  uses a link; that alone does not demonstrate the required email OTP.
  [Firebase pricing](https://firebase.google.com/pricing) distinguishes plan
  and OIDC/SAML quotas. With Identity Platform, Google's
  [USD pricing](https://cloud.google.com/identity-platform/pricing) lists
  50,000 free email/social MAUs per account, then $0.0055 per MAU up to
  100,000, with lower later tiers; OIDC/SAML has 50 free per project, then
  $0.015 per MAU. SMS, quotas, plan eligibility and other services can add
  costs. The actual provider classification, selected plan and account
  eligibility are unverified. Google's
  [privacy information](https://firebase.google.com/support/privacy)
  describes authentication data and international transfers, but does not
  establish this project's processing regions. No migration is proposed.
- **Amazon Cognito:** AWS documents
  [administrative federated linking](https://docs.aws.amazon.com/cognito/latest/developerguide/cognito-user-pools-identity-federation-consolidate-users.html)
  and cautions that linked identity attributes must be trusted. Its
  [pricing](https://aws.amazon.com/cognito/pricing/) describes passwordless
  email in Essentials, an indefinite 10,000 direct/social MAU free tier for
  Lite/Essentials per account or organization (not GovCloud), and 50
  SAML/OIDC MAUs free per account or organization. Above that, the listed
  SAML/OIDC price is $0.015 per MAU; AWS's Essentials example uses $0.015
  per direct/social MAU above the free tier. Plus has no direct/social free
  tier; email and other services can cost extra. Actual rate, provider
  classification and eligibility must be confirmed. AWS states user profiles
  are stored in the user pool's selected region, while
  [optional features can route data elsewhere](https://docs.aws.amazon.com/cognito/latest/developerguide/security-cognito-regional-data-considerations.html).
  Full D146 compatibility, recovery and processing are unverified. The
  documented privileged link operation alone is not safe-link proof.

Microsoft's [data residency documentation](https://learn.microsoft.com/en-us/entra/fundamentals/data-residency)
describes external-tenant storage geography and component-specific exceptions;
tenant location selection is not proof of US-only processing. Google and
Microsoft upstream federation, email delivery, logs, support and backup
locations must be assessed separately with applicable agreements. The reported
US customer-tenant selection alone is not a complete residency assessment.

## Migration and rollback

The MVP is fresh-start; migration here means a future identity-provider change,
not importing the legacy poker application. The local spike can be disabled by
stopping its owned server and removing only the three local configuration
settings, with appropriate local session cleanup as described in the
[web guide](../../web/README.md#rollback). This has not been exercised as a
provider or production rollback and does not revoke upstream sessions.

**Proposed future runbook, not executed or authorized:**

1. Obtain product/security approval for destination provider, verified identity
   mapping, recovery policy, retention, cost and a rollback window. Inventory
   supported methods and user-consented data; never infer links from email.
2. In an isolated approved environment, prove migration with synthetic accounts,
   preserve a secure mapping and audit, test collisions and recovery, and
   separately verify provider/session revocation and the post-cutover path.
3. Take approved, restorable configuration/data backups; define cutover
   criteria, stop conditions, account communication and a designated owner.
   Verify that reverse mapping and old-provider access are actually possible.
4. Exercise a staged cutover and rollback in the isolated environment. Reconcile
   identities and any changes made during cutover; abort rather than overwrite
   newer activity or silently merge accounts. Record only sanitized evidence.
5. Production change, tenant deletion, secret rotation and cleanup require
   separate authorization. Until rollback is rehearsed, it is a proposal, not
   an operational guarantee. See Microsoft's
   [user migration guidance](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-migrate-users).

## Acceptance status

AC-AUTH-01 and TC-AUTH-01 are **user-verified complete** based on the explicit
2026-12-21 confirmation that all outstanding manual acceptance/test cases
passed. Automated local validation is recorded separately in [progress](../progress.md#auth-01-partial-evidence)
and the [review record](../reviews/AUTH-01-review.md). The user attestation is
not independently reproduced; no protocol traces, scenario-level output or
hosted CI run is claimed.

This closes AUTH-01 as a provider-validation task, not as implementation or
production approval. Project-specific provider eligibility, cost and processing
locations remain gated by AZ-01; migration/rollback must be rehearsed before
deployment. The spike still does not implement API token validation,
application-managed linking/recovery or authorization.
