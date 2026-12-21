# AUTH-01 local identity spike learning notes

## Approved slice and boundary

This began as the approved local email-OTP and Google slice of AUTH-01. The
user confirmed on 2026-12-21 that all outstanding manual acceptance/test cases
passed; the provider-validation task is recorded complete on that basis.
Automated checks and user-verified manual outcomes remain distinct evidence
types. This local spike still does not implement backend token validation,
application-managed linking/unlinking, recovery or authorization. The existing
API-01 foundation is complete; work/school federation is deferred under D146.

## Concepts and trade-offs

- OIDC gives a browser an identity session; it does not grant application roles
  or ownership. AUTH-02 still owns group-scoped authorization.
- Authorization code + PKCE protects code redemption. State and nonce bind the
  response to its initiating interaction. Delegate protocol handling to MSAL;
  never turn a decoded token or query parameter into a trusted API principal.
- The React SPA is a public client with no client secret. Google's separate
  Web OAuth client federates into Entra and keeps its secret outside the SPA.
- Keep identity keys tied to validated issuer/subject, not email equivalence.
  This slice creates no application accounts or profile links.
- Redirect flow avoids popup dependency. The approved cross-tab slice changes
  the MSAL cache from session storage to shared browser local storage. This can
  retain identity data beyond one tab and is accessible to same-origin
  JavaScript; production session architecture is not selected.
- The isolated lazy-loaded route preserves synthetic prototype behavior. Only
  the registered localhost origin can start the provider flow.

## Debugging lesson

React StrictMode can run initialization effects twice. Sharing the SDK startup
promise avoids consuming a redirect twice while effect cleanup prevents stale
UI updates. SDK callback failures must not fall through to an older cached
identity. Logout failure must not keep reporting a potentially cleared session.
AUTH01-R01 showed that component error state alone does not invalidate a
module-cached session. Failed logout now invalidates that snapshot until a full
reload, including after navigating away and back. Redirect processing remains
single-use. The regression uses the real wrapper with a mocked SDK that clears
its accounts before rejecting logout; it failed before the fix and passed after.

Cross-tab updates must wait for MSAL's shared cache to converge rather than
trusting another tab's status alone. The local spike rejects conflicting
accounts and propagates logout failure; neither mechanism is server-side
authorization or upstream session revocation. A user-reported live retest of
all three sign-in methods and three-tab sign-out is recorded in the
[provider validation](AUTH-01-provider-validation.md#evidence-and-boundaries).
AUTH01-R03 showed that even a delayed sign-in for the same account can cancel a
logout deadline. Treating overlapping sign-in as a conflict until logout and
cache synchronization finish prevents the stale session from reappearing.

The installed MSAL declarations put `navigateToLoginRequestUrl` on
`handleRedirectPromise` options. Checking the actual version's declarations,
rather than copying a different version's configuration, kept the integration
type-safe. The first typecheck also caught a test constructing `AuthError`
without its required message; the test was corrected.

## Evidence and limits

The [provider validation and outstanding gates](AUTH-01-provider-validation.md)
separates local mocked rejection tests, user reports, proposed provider tests,
identity mapping, recovery decisions, published pricing and rollback planning.
No provider link, unlink, recovery or production migration is implemented.

On 2026-12-18, the wrapper's mocked state, nonce, invalid-grant and denial
rejections all preserved fail-closed behavior; the callback component also
cleared synthetic response data after rejection. From `web`, the focused test
command passed 19/19, `npm.cmd run test` passed 46/46 across 6 files, and
`npm.cmd run test:e2e -- --workers=2` passed 18/18. Typecheck, lint and build
passed; the build retained the existing chunk-size warning. These tests do not
perform real provider protocol validation.

From `web`, `npm.cmd run lint`, `npm.cmd run typecheck`, `npm.cmd run test`
(41/41 across 6 files), `npm.cmd run build` and `npm.cmd run test:e2e`
(18/18 desktop/phone checks) passed. The existing bundle-size warning remains;
the MSAL spike is a separate lazy bundle.

The 17 added unit/component tests use synthetic SDK/configuration fixtures. The
two added browser checks prove the local gate and forged-callback rejection on
the test origin, not real provider sign-in, protocol validation or recovery.
These automated checks do not prove live email/Google/Microsoft login or
provider cost/location behavior. No hosted CI or new independent AUTH-01
review is claimed by this implementation.

For the approved AUTH01-R01 fix, `npm.cmd run test -- src\auth\authClient.test.ts
src\pages\IdentitySpike.test.tsx` passed 15/15 tests, followed by
`npm.cmd run typecheck` and `npm.cmd run lint`. This focused check is not a new
full-suite or live-provider validation.

## User-reported Microsoft test and scope clarification (2026-12-18)

The user configured personal Microsoft federation in the test customer tenant.
An initial sign-in returned `unauthorized_client`; after the user corrected a
client ID mismatch, the user reported "Browser identity session available".
The user confirmed sign-out remained effective after refresh and reported
Google and email OTP still worked. These are user-observed results, not
independently observed protocol validation or account-linking proof.

The user approved [D146](../decision-register.md#d146--personal-microsoft-accounts-for-mvp-sign-in):
personal Microsoft accounts remain in MVP and work/school federation is
deferred. An experimental workforce provider was configured, but its option
was not visible on the hosted page; no workforce sign-in result was obtained.
The user later reported deselecting the workforce provider from the user flow
and successfully retesting personal Microsoft sign-in. The provider, app and
secret were not removed. Credential rotation and tenant cleanup require
separate approval.

The identity page now describes personal Microsoft as a tenant-dependent
option rather than claiming federation is unimplemented. This is a wording
change only: provider availability comes from Entra, not the SPA, and a
browser identity session is not application authorization. The focused
identity page suite passed 9/9 and its browser suite passed 2/2; typecheck and
lint also passed.

## User-reported manual checks (2026-12-18)

Saved with explicit user approval. Browser: Microsoft Edge 159.0.4402.55
(Official build, 64-bit). The user performed these checks on the local spike;
the assistant did not inspect the browser, credentials, local configuration
contents, tokens or protocol responses.

- Email OTP: the user confirmed "Browser identity session available" after
  verification.
- Google: the user confirmed "Browser identity session available" after
  signing in with the permitted test account.
- Sign-out: the user reported performing sign-out after each method. Following
  the Google sign-out, the user explicitly confirmed "Not signed in" after
  refreshing and opening `/sign-in`. Upstream Google logout and API-session
  revocation were not tested.
- Abandoned sign-in: the hosted page had no Cancel option. Using browser Back
  returned to the sign-in page; after refresh the user confirmed no session
  was created. This does not test a provider cancellation/error response.
- Bare callback: opening `/auth/callback` while signed out showed
  "Not signed in - No completed sign-in response is available". No automatic
  sign-in was reported.
- Registration: the user confirmed the SPA redirect URI was exactly
  `http://localhost:5173/auth/callback` and both implicit-grant checkboxes were
  unchecked.

These are user-observed functional outcomes, not independent validation or
cryptographic evidence. No duplicate-account, linking/unlinking, recovery,
expired/reused-code, issuer/audience/state/nonce abuse, or Microsoft account
compatibility result follows from these 2026-12-18 checks alone.

## User-verified AUTH-01 acceptance confirmation (2026-12-21)

The user explicitly confirmed that all outstanding AUTH-01 acceptance and test
cases were manually tested and passed. This confirmation is recorded as
user-verified evidence in the [provider-validation record](AUTH-01-provider-validation.md)
and [progress](../progress.md#auth-01-partial-evidence). The confirmation did
not include scenario-level outputs, test IDs or a tested revision; the assistant
did not independently observe tenant behavior or protocol responses.

Learning takeaway: a successful provider-validation task is not equivalent to
application security controls being implemented. Keep the approved D147
linking/recovery safeguards and backend token/authorization work explicit for
their later implementation tasks. Exact provider eligibility, cost and data
locations remain AZ-01 gates; migration/rollback remains a deployment gate.
