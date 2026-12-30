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
  await page.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function connectRealtime(_session, _group, _game, refresh) {
      await refresh(); return { setGame: async () => {}, stop: async () => {} };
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

test('synthetic owner and recipient decline then accept ownership across two sessions', async ({ context, page }) => {
  test.setTimeout(60000)
  const groupId = '11111111-1111-1111-1111-111111111111'
  const ownerAccountId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
  const recipientAccountId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb'
  const transferId = 'cccccccc-cccc-cccc-cccc-cccccccccccc'
  let ownerRole = 'Owner'
  let recipientRole = 'Player'
  let pending = false
  let accepted = false

  await page.addInitScript(() => localStorage.setItem('synthetic-account', 'owner'))
  const recipientPage = await context.newPage()
  await recipientPage.addInitScript(() => localStorage.setItem('synthetic-account', 'recipient'))

  for (const browserPage of [page, recipientPage]) {
    await browserPage.route('**/src/auth/authConfig.ts*', route => route.fulfill({
      contentType: 'text/javascript',
      body: `export function readAuthConfig() {
        return { valid: true, config: { apiScope: 'synthetic-scope' } };
      }`,
    }))
    await browserPage.route('**/src/auth/authClient.ts*', route => route.fulfill({
      contentType: 'text/javascript',
      body: `export async function getAuthSession() {
        const account = localStorage.getItem('synthetic-account');
        return { signedIn: true, syncing: false, accountKey: 'synthetic-' + account,
          getAccessToken: async () => account === 'owner' ? 'synthetic-owner' : 'synthetic-recipient',
          subscribe: (listener) => { listener(); return () => {}; } };
      }`,
    }))
    await browserPage.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
      contentType: 'text/javascript',
      body: `export async function connectRealtime(_session, _group, _game, refresh) {
        await refresh(); return { setGame: async () => {}, stop: async () => {} };
      }`,
    }))
    await browserPage.route('**/api/v1/groups/**', async route => {
      const request = route.request()
      const path = new URL(request.url()).pathname
      const token = request.headers().authorization?.replace('Bearer ', '')
      const isOwner = token === 'synthetic-owner'
      let response: unknown
      let status = 200

      if (path === '/api/v1/groups/') {
        response = [{
          id: groupId,
          name: 'Synthetic ownership group',
          currencyCode: 'USD',
          timeZoneId: 'UTC',
          defaultBuyInAmount: 10,
          defaultPointsPerBuyIn: 200,
          playerEntryMode: 'OrganizerOnly',
          isArchived: false,
          settingsVersion: 1,
        }]
      } else if (path.endsWith('/access')) {
        const role = isOwner ? ownerRole : recipientRole
        response = {
          role,
          allowedOperations: role === 'Owner' ? ['ChangeGroupSettings', 'ManageMembers', 'TransferOwnership']
            : role === 'Organizer' ? ['ChangeGroupSettings', 'ManageMembers'] : [],
        }
      } else if (path.endsWith(`/ownership-transfers/`) || path.endsWith('/ownership-transfers')) {
        if (request.method() === 'POST') {
          const input = request.postDataJSON()
          expect(input).toEqual({ recipientAccountId })
          pending = true
          status = 201
          response = {
            id: transferId,
            recipientAccountId,
            initiatorAccountId: ownerAccountId,
            previousOwnerAccountId: ownerAccountId,
            expiresAt: '2027-01-03T00:00:00Z',
          }
        } else {
          response = {
            currentAccountId: isOwner ? ownerAccountId : recipientAccountId,
            candidates: isOwner && !accepted
              ? [{ accountId: recipientAccountId, profileName: 'Synthetic recipient' }] : [],
            requests: pending ? [{
              id: transferId,
              recipientAccountId,
              initiatorAccountId: ownerAccountId,
              previousOwnerAccountId: ownerAccountId,
              expiresAt: '2027-01-03T00:00:00Z',
            }] : [],
          }
        }
      } else if (path === `/api/v1/groups/${groupId}/ownership-transfers/${transferId}/decision`) {
        expect(request.method()).toBe('POST')
        const input = request.postDataJSON()
        if (input.accept) {
          accepted = true
          ownerRole = 'Player'
          recipientRole = 'Owner'
        }
        pending = false
        status = 204
        response = null
      } else if (path.endsWith('/profiles')) {
        response = []
      } else if (path.endsWith('/invitations')) {
        response = { requireEmailApproval: false, invitations: [], requests: [] }
      } else if (path.endsWith('/claims')) {
        response = { code: null, requests: [] }
      } else if (path === `/api/v1/groups/${groupId}`) {
        response = {
          id: groupId,
          name: 'Synthetic ownership group',
          currencyCode: 'USD',
          timeZoneId: 'UTC',
          defaultBuyInAmount: 10,
          defaultPointsPerBuyIn: 200,
          playerEntryMode: 'OrganizerOnly',
          isArchived: false,
          settingsVersion: 1,
        }
      } else {
        throw new Error(`Unexpected synthetic ownership route: ${request.method()} ${path}`)
      }

      await route.fulfill({ status, ...(response === null ? {} : { json: response }) })
    })
  }

  await page.goto('/groups')
  await page.getByRole('button', { name: 'Manage ownership transfers' }).click()
  await page.getByLabel('Registered recipient').click()
  await page.getByRole('option', { name: `Synthetic recipient (${recipientAccountId})` }).click()
  await page.getByRole('button', { name: 'Request ownership transfer' }).click()
  await expect(page.getByText('Ownership transfer requested.')).toBeVisible()

  await recipientPage.goto('/groups')
  await recipientPage.getByRole('button', { name: 'Manage ownership transfers' }).click()
  await recipientPage.getByLabel('I accept ownership of this group').check()
  await recipientPage.getByRole('button', { name: 'Decline ownership' }).click()
  await expect(recipientPage.getByText('Ownership declined.')).toBeVisible()
  await expect(recipientPage.getByText('No pending ownership transfers.')).toBeVisible()
  expect(accepted).toBe(false)

  await page.getByRole('button', { name: 'Refresh ownership transfers' }).click()
  await page.getByLabel('Registered recipient').click()
  await page.getByRole('option', { name: `Synthetic recipient (${recipientAccountId})` }).click()
  await page.getByRole('button', { name: 'Request ownership transfer' }).click()

  await recipientPage.getByRole('button', { name: 'Refresh ownership transfers' }).click()
  await recipientPage.getByLabel('I accept ownership of this group').check()
  await recipientPage.getByRole('button', { name: 'Accept ownership' }).click()
  await expect(recipientPage.getByText('Ownership accepted. Select the group to refresh your access.')).toBeVisible()
  expect(accepted).toBe(true)

  await recipientPage.reload()
  await expect(recipientPage.getByRole('textbox', { name: 'Name', exact: true })).toHaveValue('Synthetic ownership group')
  await expect(recipientPage.getByRole('button', { name: 'Save settings' })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('textbox', { name: 'Name', exact: true })).toHaveValue('Synthetic ownership group')
  await expect(page.getByLabel('Default buy-in amount')).toBeDisabled()
})
