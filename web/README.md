# Poker AI web design system

The `web` project establishes the approved React, TypeScript, Vite and
Material UI foundation. The overview, game and financial examples remain synthetic.
The separate `/groups` route uses the authenticated group administration API.
AUTH-01's identity spike alone does not grant application authorization.

## Commands

```powershell
npm install
npm run typecheck
npm run lint
npm run test
npm run build
npx playwright install chromium
npm run test:e2e
```

## Theme setup

Wrap presentation components in `ThemeProvider` with `theme` from
`src/theme.ts`, and include `CssBaseline`. The theme owns palette,
typography, spacing, radius, breakpoints and focused-state overrides.

## Components

- `AppShell`: provide a page title and optional action controls. Put page
  content in the children slot. AppShell uses a semantic `h1` and `<main>`.
- `StatusAlert`: pass `success`, `info`, `warning` or `error` as `tone`; use
  the title and body for visible and screen-reader text.
- `ConfirmDialog`: pass `title`, `description`, callbacks and optional
  `confirmLabel`. It focuses Cancel on open, traps dialog focus, restores the
  trigger on close and keeps callbacks synthetic until a later authorized task
  supplies real use cases.

## Accessibility conventions

- Never rely on color alone; pair state with text or an icon.
- Preserve visible `:focus-visible` rings and do not remove button outlines.
- Keep dialog focus inside, restore trigger focus and support Escape.
- Provide labels and helper text for form fields.
- Use semantic headings and table names.
- Respect `prefers-reduced-motion` with no meaningful animation.
- Keep narrow layouts free of horizontal page overflow.

## GRP-01 local group settings

The `/groups` route creates groups and manages settings and accountless profiles.
Start the API on `127.0.0.1:5080`; Vite proxies `/api` to it. Apply the current
EF migrations to a disposable local database before use. Configure the API's
`Authentication__Authority`, `Authentication__Issuer` and
`Authentication__Audience`, and add the public delegated API scope as
`VITE_POKER_API_SCOPE` to `web/.env.local`. The provider must be configured to
issue access tokens for that scope and audience. These values are configuration,
not secrets; never put tokens or credentials in the file.

After confirming `ConnectionStrings__PokerDatabase` points to the intended
disposable local database, apply migrations from the repository root:

```powershell
dotnet tool run dotnet-ef database update --project .\backend\src\Poker.Infrastructure\Poker.Infrastructure.csproj --startup-project .\backend\src\Poker.Api\Poker.Api.csproj --configuration Release
```

Sign out and sign in again after configuring the scope, then open `/groups`.
The server validates every token and group operation. The local identity spike,
live provider metadata/JWKS retrieval and production token issuance are not
proof that a particular API registration is configured correctly.

## AUTH-01 local identity spike (partial)

The `/sign-in` and `/auth/callback` routes use `@azure/msal-browser` with
authorization code + PKCE and an Entra External ID customer tenant. Select email
one-time passcode, Google or personal Microsoft on a suitably configured
Entra-hosted page; the SPA does not collect passwords, verification codes or
provider credentials. Personal Microsoft federation has user-reported test
evidence; work/school federation is deferred under D146. Linking/unlinking
and recovery are not implemented by the spike.
The prototype routes remain synthetic and are intentionally not protected by
this spike.

The local spike uses MSAL's shared browser cache and synchronizes one account
across tabs in the same browser profile and origin. Sign out before switching
accounts. Shared browser storage can retain identity data beyond a tab's
lifetime and is accessible to same-origin JavaScript; this is not a production
session design. Local sign-out updates other app tabs but does not guarantee
upstream provider logout or revoke an API session.

### Local configuration

1. Use the isolated customer-tenant SPA registration, not the QuickStart app.
   Associate it with the user flow configured for email OTP, Google and
   personal Microsoft sign-in.
2. Register exactly `http://localhost:5173/auth/callback` under the SPA platform.
   Keep implicit access-token and ID-token grants disabled. Do not create a
   client secret for the SPA.
3. In `web`, copy `.env.example` to `.env.local` **only if `.env.local` does not
   already exist**. Otherwise edit the existing local file without discarding
   its settings. Fill in these public values from the portal:

   ```dotenv
   VITE_ENTRA_CLIENT_ID=<spike application client ID>
   VITE_ENTRA_TENANT_ID=<customer directory tenant ID>
   VITE_ENTRA_SUBDOMAIN=<primary domain prefix before .onmicrosoft.com>
   ```

   Vite embeds all `VITE_` variables in the browser bundle. These identifiers
   are not secrets. Never put tokens, passwords or Google client secrets in
   this file; Google credentials belong in the Entra provider configuration
   and an approved secret store.
4. Stop your existing Vite server in its own terminal before starting this one.
   Do not kill another user's process or bypass a project lock blindly.
   From `web`, run:

   ```powershell
   npm.cmd run dev -- --host localhost --port 5173 --strictPort
   ```

5. Open `http://localhost:5173/sign-in`. Restart Vite after editing the local
   environment. Other origins, including `127.0.0.1:5173` and the automated
   test server on port 4173, deliberately cannot initiate provider sign-in.

### Manual provider validation (outstanding)

Use dedicated test accounts with no player/financial history. Do not record
screenshots of credentials or callbacks, run a Playwright trace during real
authentication, or copy callback URLs, storage contents or tokens into evidence.
Record only method, sanitized outcome, browser/version and date.

- Select **Continue to Entra sign-in**, complete email OTP, and verify that the
  app returns to the localhost callback with a browser-session status.
- Sign out, then repeat with the permitted Google test user. Leave the Google
  OAuth app in Testing; no public publication is required for this spike.
- Sign out, then repeat with a dedicated personal Microsoft test account.
- Exercise cancellation, expired/reused code and a fresh unauthenticated
  callback. Invalid responses must not create a session. A bare callback after
  sign-out reports no completed response; it does not trigger login.
- Sign out, return to `/sign-in` and confirm no local session remains. Entra
  sign-out is not a guarantee of upstream Google logout or API-session
  revocation. Test those separately before claiming end-to-end logout.
- With a dedicated test account, keep two app tabs open in the same browser
  profile. Confirm sign-in is reflected in both and in a new tab; sign out in
  one tab and confirm the others show signed-out status without reloading.
  Repeat after reload. Different profiles and private windows are separate.
  If logout fails, the cached status is invalidated across SPA navigation.
  Use **Reload identity setup** to recheck MSAL state before another attempt.
- Repeat each method in a fresh browser session. Do not infer cross-provider
  identity equivalence from matching email addresses.

MSAL owns state, nonce, PKCE and response processing. Its browser cache uses
`sessionStorage` to survive the redirect within a tab, not `localStorage`.
That cache is still accessible to same-origin JavaScript and is not an
authorization boundary. No raw claims, names, email addresses or tokens are
rendered or logged by this spike. Callback query/fragment data is cleared after
processing; a no-referrer policy prevents callback data leaking via Referer.
The API must independently validate token signatures, issuer, audience and
lifetime before any future protected use case.

### Automated evidence and remaining gates

`npm.cmd run test` covers configuration/origin rejection, SDK orchestration,
rejected redirects, tenant mismatch, ambiguous accounts, redacted errors,
callback cleanup and sign-out failure. SDK mocks are not a live OIDC provider
and do not prove cryptographic state/nonce/token validation.
`npm.cmd run test:e2e` covers the fail-closed unconfigured/wrong-origin path,
synthetic forged callback, cross-tab behavior with a mocked SDK, responsive UI
and axe, without contacting providers.

AUTH-01 remains In progress until the approved personal Microsoft audience, all live
provider journeys, linking/unlinking, recovery, duplicate-account protections,
cost/processing-location evidence and independent review are verified.
Published free allowances do not authorize spending; premium add-ons, paid
resources and production deployment remain unapproved.
The [provider validation record](../docs/learning/AUTH-01-provider-validation.md)
separates confirmed evidence from proposed tests, security decisions and the
unexercised migration/rollback plan.

### Rollback

Stop the local server and remove the three local `VITE_ENTRA_` settings to
disable sign-in. Close all dedicated test tabs. Clearing localhost site data
requires explicit approval and can affect other local applications. This spike
writes no application account, group or financial data, so no database rollback
is needed. Provider sessions can outlive browser-cache cleanup. Remove only the
spike registration's flow association or revoke Google
test credentials through a separately approved tenant cleanup; do not delete the
tenant or QuickStart resources as an implicit rollback. Migration and provider
compatibility remain gates; D147 approves recovery policy, not an
email-matching shortcut or an implemented control.

Provider references:
[Entra React SPA tutorial](https://learn.microsoft.com/en-us/entra/identity-platform/tutorial-single-page-app-react-prepare-app),
[Google federation](https://learn.microsoft.com/en-us/entra/external-id/customers/how-to-google-federation-customers),
[External ID capabilities](https://learn.microsoft.com/en-us/entra/external-id/customers/concept-supported-features-customers)
and [pricing/billing](https://learn.microsoft.com/en-us/entra/external-id/external-identities-pricing).
