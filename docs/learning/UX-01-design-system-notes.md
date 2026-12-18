# UX-01 design-system learning notes

## Tokens and components

Material UI separates theme-level tokens from component overrides. Shared
spacing, typography, palette, radius and breakpoint values keep components
consistent while semantic states remain distinct. Components should expose
labels and error text to assistive technology instead of relying on color.

## Accessibility testing

Unit tests verify accessible names and keyboard activation. Axe checks rendered
DOM violations. Playwright viewport smoke verifies the page remains usable at
desktop and phone sizes. These layers complement rather than replace manual
focus order, contrast and screen-reader review.

## Debugging lesson

React tests must clean up rendered DOM between cases. Missing cleanup can make
a later test fail on duplicate buttons or fields even when each component is
correct. Vitest setup should call Testing Library cleanup after every test.

## Component usage

Use `AppShell` for page title, optional actions and semantic main content.
Use `StatusAlert` for visible state feedback and `ConfirmDialog` for two-choice
confirmation actions. Form fields should keep associated labels and helper text.
Dialog focus starts at Cancel, cycles through available actions and restores
the trigger after close.
