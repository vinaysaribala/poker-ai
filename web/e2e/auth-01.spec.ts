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
  await expect(page.getByRole('heading', { name: 'Email-code and Google sign-in' })).toBeVisible()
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
