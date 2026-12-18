# AUTH-01 local identity spike learning notes

## Approved slice and boundary

This is the explicitly approved local email-OTP and Google slice of AUTH-01,
not the completed provider evaluation. Tenant configuration alone is not
successful sign-in evidence; later user-reported journeys are recorded below
separately from automated checks. The existing API-01 foundation is complete.
Microsoft federation, linking/unlinking, recovery and live provider abuse tests
remain outstanding under Q10.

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
- Redirect flow avoids popup dependency and uses session storage to retain the
  SDK transaction. This is less persistent than local storage but not protected
  from same-origin JavaScript. Production session architecture is not selected.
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

The installed MSAL declarations put `navigateToLoginRequestUrl` on
`handleRedirectPromise` options. Checking the actual version's declarations,
rather than copying a different version's configuration, kept the integration
type-safe. The first typecheck also caught a test constructing `AuthError`
without its required message; the test was corrected.

## Evidence and limits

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
compatibility result follows from them. AUTH-01 remains In progress.
