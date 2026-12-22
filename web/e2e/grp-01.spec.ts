import { expect, test } from '@playwright/test'

test('synthetic organizer changes defaults and player sees them read-only', async ({ page }) => {
  let role = 'Organizer'
  let group = {
    id: '11111111-1111-1111-1111-111111111111',
    name: 'Synthetic group',
    currencyCode: 'USD',
    timeZoneId: 'UTC',
    defaultBuyInAmount: 10,
    defaultPointsPerBuyIn: 200,
    playerEntryMode: 'OrganizerOnly',
    isArchived: false,
    settingsVersion: 1,
  }

  await page.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await page.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false,
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await page.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    let response: unknown
    if (path === '/api/v1/groups/') response = [group]
    else if (path.endsWith('/access')) response = {
      role,
      allowedOperations: role === 'Organizer' ? ['ChangeGroupSettings'] : [],
    }
    else if (path.endsWith('/profiles')) response = []
    else if (request.method() === 'PUT') {
      const input = request.postDataJSON()
      expect(input.expectedVersion).toBe(group.settingsVersion)
      group = { ...group, ...input, settingsVersion: group.settingsVersion + 1 }
      response = group
    } else response = group
    await route.fulfill({ json: response })
  })

  await page.goto('/groups')
  await page.getByLabel('Currency').click()
  await page.getByRole('option', { name: 'INR' }).click()
  await expect(page.getByLabel('Default buy-in amount')).toHaveValue('')
  await page.getByLabel('Default buy-in amount').fill('500')
  await page.getByRole('button', { name: 'Save settings' }).click()
  await expect(page.getByText('Group settings saved.')).toBeVisible()
  await expect(page.getByLabel('Default buy-in amount')).toHaveValue('500')

  role = 'Player'
  await page.reload()
  await expect(page.getByLabel('Default buy-in amount')).toHaveValue('500')
  await expect(page.getByLabel('Default buy-in amount')).toBeDisabled()
  await expect(page.getByRole('button', { name: 'Save settings' })).toHaveCount(0)
})
