# Legacy application analysis

## Scope and method

Read-only inspection of `pkorganizer-mobile` source and configuration. No environment values, credentials, or stored player records were inspected or copied. Findings describe implementation, not approved financial policy.

## Technology and architecture

- Angular 19, TypeScript 5.6, Ionic 8, RxJS, SCSS, and Chart.js/ng2-charts.
- Capacitor 7 packages and Android/iOS native project shells; the app is primarily an Ionic web UI packaged for mobile.
- Lazy-loaded Home, Profile, and Game modules; components call an injectable `OrganizeService`.
- `OrganizeService` stores complete `profiles` and `games` arrays through `StorageService`; `StorageService` serializes JSON into Capacitor Preferences.
- No application API client, server database, authentication flow, or synchronization layer was found in the inspected source. The data contracts are local TypeScript interfaces, not API contracts.
- Angular strict compiler options are enabled. Available tests are predominantly component/service construction smoke tests, not financial-domain tests.

Representative source: `../pkorganizer-mobile/package.json`, `src/app/app-routing.module.ts`, `src/app/services/organize.service.ts`, `src/app/services/storage.service.ts`, `src/app/model/`.

## Screens and user journeys

1. **Home:** introductory Poker Buddy landing screen and menu navigation.
2. **Profiles list:** displays profile name, phone, and email; opens profile editing or add form.
3. **Add/edit profile:** name (required), email (format validation), phone, carrier, and communication opt-in. The service supports profile deletion, but no delete action was found in the profile screens.
4. **Games list:** shows play date, player count, buy-in chips/value, total buy-ins, and playing/settled status; opens add/edit game.
5. **Add/edit game:** sets date, buy-in value/chips, per-player expense contribution, host, and selected players. Each player can edit buy-in count, returned buy-ins/chips, expense eligibility, and host status. A player/settlement segmented view shows totals and settlement transfers.
6. **Automatic settlement:** requires a return-buy-in value for every player and a zero sum of computed player balances, then calculates transfers and marks the game settled. Settled games are locked in the UI.
7. **Custom settlement:** selects a losing payer and winning recipient and enters a currency amount, constrained by remaining balances in the UI.
8. **Settlement communication:** after saving a settled game, opens a `mailto:` URL addressed to opted-in settlement participants via email and recognized carrier email-to-SMS gateways. The app composes the message; it does not itself send mail.
9. **Player statistics:** aggregates balances over games marked settled and draws a horizontal bar chart with player selection.

Representative UI files: `src/app/home/home.page.html`, `src/app/profile/index/index.component.html`, `src/app/profile/profile/profile.component.html`, `src/app/game/index/index.component.html`, `src/app/game/game/game.component.html`, `src/app/home/stats.page/`.

## Local data shape

- `Profile`: numeric `id`, name, email, phone, carrier, opt-in.
- `Game`: numeric `id`, play date, buy-in value, buy-in points, expense amount, host id, total buy-ins, settled flag, player count, embedded players, embedded settlements.
- `Player`: profile/game ids, buy-ins, optional returned buy-ins and balance, settled/host/expense-eligibility flags, optional expense buy-ins.
- `Settlement`: payer id, payee id, amount.
- Storage keys are `profiles` and `games`; games embed players and settlements. There is no schema version or migration layer in the observed storage code.

Sources: `src/app/model/profile.ts`, `game.ts`, `player.ts`, `settlement.ts`, `src/app/services/organize.service.ts`.

## Observed financial behavior (not approved policy)

- New games default to a buy-in value of 10 and 200 buy-in points; new participants default to one buy-in. These are implementation defaults, not confirmed product requirements.
- The player editor converts chips to returned buy-ins by dividing by game buy-in points and formatting to two decimals; the reverse conversion rounds returned buy-ins multiplied by buy-in points.
- In `setPlayer`, when returned buy-ins are present and nonnegative, the displayed balance in buy-in units is calculated as:

  `returnBuyIns - buyIns - expenseBuyIns + hostContributionUnits`

- A player marked `canAddExpenses` receives `expenseBuyIns` equal to the game's per-contributor expense value. Total host contribution units are calculated as expense value multiplied by the number of selected eligible contributors. The UI adds those units to the host's return total and adds the aggregate back to the host balance. The intended economic interpretation, especially whether the host is also a contributor, needs confirmation.
- Automatic settlement blocks if a participant lacks returned buy-ins or if the sum of player balances is not exactly zero. The alert asks the user to adjust returns. Floating-point arithmetic is used for these quantities.
- Settlement generation adjusts winner and loser balances by existing custom settlement amounts divided by buy-in value, tries exact equal-and-opposite matches first, then greedily applies a partial payment between the first remaining winner and loser. Transfer amounts are in currency (`buy-in units * buy-in value`).
- Custom settlement UI filters from negative to positive balances and constrains amount by the two participants' residuals. This is client-side validation; no independently enforced server rule exists.
- Statistics use `(returnBuyIns - buyIns) * buyInValue` across settled games. The observed formula does not include expense buy-ins or host contribution units. Whether that omission is intended is unknown.
- Game save calculates `totalBuyIns` from `buyIns` only, while the game screen's displayed total includes `expenseBuyIns`; the field and display can therefore diverge.

Primary source: `src/app/game/game/game.component.ts` (`setPlayer`, `save`, `settle`, `settleGame`, `settleMatch`, `settleUmatch`, `getTotalBuyInsFromContributors`) and `src/app/home/stats.page/stats.page.ts` (`calculateBalances`).

## Validations and error handling

- Profile form requires a name and validates email format; phone, carrier, and opt-in are not consistently required.
- Game forms require core values/players and apply some minimums, but validation is primarily UI form validation. No server-side validation exists.
- Game settlement is blocked when return values are missing or balances do not sum to zero. Custom amount max is derived client-side.
- Some reads and subscriptions log to the console or show generic toasts; storage JSON parse errors are not translated into recovery guidance.
- Existing specs mostly assert that components/services can be created; they do not prove financial invariants or settlement output.

## Notable risks and technical debt to verify

- Contact and financial details are stored on-device in app-managed JSON with no observed app-level authentication, authorization, encrypted sync, or server backup. Platform storage guarantees and device backup behavior must be assessed separately; do not claim the data is encrypted.
- Whole-array persistence has no explicit schema migration, transaction boundary, multi-device conflict handling, or audit trail.
- Type/data mismatch: `Game.hostId` is declared numeric, while the game selector stores a player object and the UI later reads `hostId.profileId`.
- `GameComponent.buildForm` initializes the play-date control from `model.name`, although the model field is `playDate`.
- New and updated game totals use different definitions, as noted above.
- The add-player navigation supplies a return URL, but profile save/cancel routes to a fixed location; the expected return flow may not be honored.
- Profile `email`/`phone` values are sent into a system mail client through a URI. Recipient visibility, carrier-gateway delivery, consent wording, and unsupported carriers need product/privacy review.
- Component orchestration, forms, persistence, balance logic, and settlement algorithms are coupled in a large game component.

These are source-level observations or likely defects, not a financial-policy verdict.

## Reuse and migration opportunities

- Preserve the concepts of profiles, games, game participants, buy-ins/returns, expenses, settlements, and settled-game statistics.
- Use the legacy UI/workflows as discovery input, not as a schema contract. D069 excludes imports.
- Extract formulas and settlement examples into owner-reviewed specifications before reimplementation. Use synthetic examples only.

## Original discovery questions

1. Are expenses pooled, paid by the host, or split among eligible contributors? Can the host contribute too?
2. What are the authoritative units for buy-ins, chip returns, expenses, and settlements? Which currencies are supported?
3. What precision, rounding mode, and tolerances apply to fractional buy-ins and chip conversions?
4. Should automatic settlement optimize for fewest transfers, deterministic ordering, or another objective? How are manual transfers incorporated?
5. Can a settled game be reopened, corrected, reversed, or deleted? What audit/approval trail is required?
6. Should statistics include expenses, host reimbursements, and corrections?
7. What contact-data consent, notification channels, and retention rules are required?

## Evidence pointers

All paths below are relative to the workspace root through `../pkorganizer-mobile/`:

- Routes and module structure: `src/app/app-routing.module.ts`, `src/app/game/game-routing.module.ts`, `src/app/profile/profile-routing.module.ts`.
- Models and persistence: `src/app/model/*.ts`, `src/app/services/organize.service.ts`, `src/app/services/storage.service.ts`.
- Game editing and settlement: `src/app/game/game/game.component.ts` and `.html`.
- Profile flows and validation: `src/app/profile/profile/profile.component.ts` and `.html`.
- Email composition: `src/app/services/email.service.ts`.
- Statistics: `src/app/home/stats.page/stats.page.ts`.
- Toolchain and test configuration: `package.json`, `angular.json`, `tsconfig.json`, and `src/**/*.spec.ts`.

## Independent review addendum

- Editing controls lock after settlement, but the delete button remains enabled (game.component.html:249, game.component.ts:403–425). D038 replaces unrestricted deletion.
- Conversion at game.component.ts:227–240 returns a formatted string. The reduction at 278–282 risks concatenation. At 200 points per unit, legacy conversion of 1 and 399 points gives 0.01 and 2.00. D005 preserves the exact total of 2.
- Lines 158–162 compute from prior expense and host fields while replacing them. Lines 331–401 mutate residuals and can emit zero transfers. Recalculate from a complete snapshot and test per-player residuals.
- stats.page.ts:23–45 accumulates without clearing on repeated emissions. D039 retains poker-only reporting. Repeated loads must produce the same totals.
- D069 selects a fresh start. No import workflow is planned. The legacy questions above are historical discovery prompts.

See the [decision register](decision-register.md) and [remaining decisions](open-questions.md).
