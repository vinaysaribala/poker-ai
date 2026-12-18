# Poker AI web design system

The `web` project establishes the approved React, TypeScript, Vite and
Material UI foundation. It contains synthetic component examples only; it does
not implement authentication, financial authority or live server state.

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
