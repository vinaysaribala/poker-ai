import { expect, test } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'

test('local identity gate is accessible and a forged callback grants no session', async ({ page }) => {
  const externalRequests: string[] = []
  page.on('request', (request) => {
    if (!request.url().startsWith('http://127.0.0.1:4173/')) {
      externalRequests.push(new URL(request.url()).origin)
    }
  })
  await page.setViewportSize({ width: 320, height: 720 })
  await page.goto('/sign-in')
  await expect(page.getByRole('heading', { name: 'Test identity sign-in' })).toBeVisible()
  await expect(page.getByText('Identity setup or callback failed')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Continue to Entra sign-in' })).toHaveCount(0)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  expect((await new AxeBuilder({ page }).analyze()).violations).toEqual([])

  await page.goto('/auth/callback?code=synthetic-untrusted-code#state=synthetic-untrusted-state')
  await expect(page.getByText('Identity setup or callback failed')).toBeVisible()
  await expect(page).toHaveURL('http://127.0.0.1:4173/auth/callback')
  await expect(page.getByRole('button', { name: 'Sign out of Entra' })).toHaveCount(0)
  expect(externalRequests).toEqual([])
})

test('shares a synthetic identity session across tabs and clears it on sign-out', async ({ context, page }) => {
  await context.route('**/*', (route) => {
    const origin = new URL(route.request().url()).origin
    return origin === 'http://127.0.0.1:4173' || origin === 'http://localhost:5173'
      ? route.continue()
      : route.abort()
  })
  await context.route('**/src/auth/authConfig.ts*', (route) => route.fulfill({
    contentType: 'text/javascript',
    body: `
      export function readAuthConfig() {
        return { valid: true, config: {
          clientId: '11111111-2222-3333-4444-555555555555',
          tenantId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
          authority: 'https://exampletest.ciamlogin.com/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
          redirectUri: location.origin + '/auth/callback',
        } }
      }
    `,
  }))
  await context.route('**/node_modules/.vite/deps/@azure_msal-browser.js*', (route) => route.fulfill({
    contentType: 'text/javascript',
    body: `
      export class AuthError extends Error {}
      export const BrowserCacheLocation = { LocalStorage: 'localStorage' }
      export const EventType = { LOGOUT_SUCCESS: 'msal:logoutSuccess' }
      export const LogLevel = { Error: 0 }
      const account = {
        homeAccountId: 'synthetic-home', localAccountId: 'synthetic-local',
        tenantId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
      }
      export class PublicClientApplication {
        callbacks = []
        async initialize() {}
        async handleRedirectPromise() {
          const redirected = sessionStorage.getItem('synthetic-redirect')
          sessionStorage.removeItem('synthetic-redirect')
          return redirected ? { account } : null
        }
        getAllAccounts() { return localStorage.getItem('synthetic-account') ? [account] : [] }
        setActiveAccount() {}
        addEventCallback(callback) { this.callbacks.push(callback); return 'callback' }
        async loginRedirect() {
          localStorage.setItem('synthetic-account', '1')
          sessionStorage.setItem('synthetic-redirect', '1')
          location.assign('/auth/callback')
        }
        async logoutRedirect(request) {
          localStorage.removeItem('synthetic-account')
          for (const callback of this.callbacks) {
            callback({ eventType: 'msal:logoutSuccess', correlationId: request.correlationId })
          }
          location.assign('/auth/callback')
        }
      }
    `,
  }))

  const second = await context.newPage()
  await page.goto('/sign-in')
  await second.goto('/sign-in')
  await expect(page.getByText('Not signed in')).toBeVisible()
  await expect(second.getByText('Not signed in')).toBeVisible()

  await page.getByRole('button', { name: 'Continue to Entra sign-in' }).click()
  await expect(page.getByText('Browser identity session available')).toBeVisible()
  await expect(second.getByText('Browser identity session available')).toBeVisible()
  await expect(second.getByRole('button', { name: 'Continue to Entra sign-in' })).toHaveCount(0)

  const third = await context.newPage()
  await third.goto('/sign-in')
  await expect(third.getByText('Browser identity session available')).toBeVisible()
  await second.getByRole('button', { name: 'Sign out of Entra' }).click()
  await expect(page.getByText('Not signed in')).toBeVisible()
  await expect(second.getByText('Not signed in')).toBeVisible()
  await expect(third.getByText('Not signed in')).toBeVisible()
  await page.reload()
  await expect(page.getByText('Not signed in')).toBeVisible()
})
