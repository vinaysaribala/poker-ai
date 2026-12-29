import { expect, test } from '@playwright/test'

test('local invitation profile claim requires explicit recipient request and manager verification', async ({ page }) => {
  const groupId = '11111111-1111-1111-1111-111111111111'
  const profileId = '22222222-2222-2222-2222-222222222222'
  const invitationId = '33333333-3333-3333-3333-333333333333'
  const requestId = '44444444-4444-4444-4444-444444444444'
  const token = 'D'.repeat(64)
  let pending = false
  let created = false
  let consumed = false
  let revoked = false
  let linked = false

  await page.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await page.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: 'synthetic-local-session',
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await page.route('**/api/v1/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const groupPath = `/api/v1/groups/${groupId}`
    let response: unknown
    let status = 200
    if (path === '/api/v1/groups/') response = [{
      id: groupId, name: 'Synthetic invitation group', currencyCode: 'USD', timeZoneId: 'UTC',
      defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly',
      isArchived: false, settingsVersion: 1,
    }]
    else if (path.endsWith('/access')) response = {
      role: 'Owner', allowedOperations: ['ManageMembers', 'ChangeGroupSettings'],
    }
    else if (path.endsWith('/profiles')) response = [{
      id: profileId, displayName: 'Synthetic profile', isAccountless: !linked, profileVersion: 1,
    }]
    else if (path === groupPath) response = {
      id: groupId, name: 'Synthetic invitation group', currencyCode: 'USD', timeZoneId: 'UTC',
      defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly',
      isArchived: false, settingsVersion: 1,
    }
    else if (path === groupPath + '/invitations' && request.method() === 'POST') {
      expect(request.postDataJSON()).toEqual({ email: null, profileId })
      created = true
      status = 201
      response = { id: invitationId, token, expiresAt: '2027-01-03T00:00:00Z' }
    }
    else if (path === '/api/v1/invitations/accept') {
      expect(request.postDataJSON()).toEqual({ token, claimProfile: true })
      if (consumed || revoked) { status = 404; response = {} }
      else {
        consumed = true
        pending = true
        response = { requestId, state: 'PendingApproval' }
      }
    }
    else if (path.endsWith(`/requests/${requestId}/decision`)) {
      expect(request.postDataJSON()).toEqual({
        approve: true, identityVerified: true, profileId, profileVersion: 1,
      })
      pending = false
      linked = true
      response = { requestId, state: 'Accepted' }
    }
    else if (path.endsWith('/invitations/' + invitationId) && request.method() === 'DELETE') {
      revoked = true
      await route.fulfill({ status: 204 })
      return
    }
    else if (path === groupPath + '/invitations') response = {
      requireEmailApproval: false,
      invitations: created ? [{ id: invitationId, expiresAt: '2027-01-03T00:00:00Z',
        isEmail: false, isConsumed: consumed, isRevoked: revoked }] : [],
      requests: pending ? [{
        id: requestId, applicantAccountId: '55555555-5555-5555-5555-555555555555',
        profileName: 'Synthetic profile', profileId, profileVersion: 1, expiresAt: '2027-01-10T00:00:00Z',
      }] : [],
    }
    else throw new Error(`Unexpected synthetic invitation route: ${request.method()} ${path}`)
    await route.fulfill({ status, json: response })
  })

  await page.goto('/groups')
  await expect(page.getByLabel('Optional profile claim')).toHaveText('Membership only')
  await page.getByLabel('Optional profile claim').click()
  await page.getByRole('option', { name: `Synthetic profile (${profileId})` }).click()
  await page.getByRole('button', { name: 'Create local invitation' }).click()
  await expect(page.getByLabel('Single-use invitation link')).toHaveValue(new RegExp(`/invitations#${token}$`))
  const link = await page.getByLabel('Single-use invitation link').inputValue()
  await page.goto(link)
  await expect(page.getByLabel('Invitation token')).toHaveValue(token)
  expect(new URL(page.url()).hash).toBe('')
  expect(consumed).toBe(false)
  await page.getByLabel('Explicitly request the profile').check()
  await page.getByRole('button', { name: 'Accept invitation' }).click()
  await expect(page.getByText('Request submitted.', { exact: false })).toBeVisible()
  expect(linked).toBe(false)

  await page.goto('/groups')
  const approve = page.getByRole('button', { name: 'Approve request' })
  await expect(approve).toBeDisabled()
  await page.getByLabel('I verified the identity for Synthetic profile').check()
  await approve.click()
  await expect(page.getByText('Request approved.', { exact: true })).toBeVisible()
  expect(linked).toBe(true)
  await page.getByRole('button', { name: 'Revoke invitation' }).click()
  await expect(page.getByText('Invitation revoked.', { exact: false })).toBeVisible()
  await page.goto(link)
  await page.getByLabel('Explicitly request the profile').check()
  await page.getByRole('button', { name: 'Accept invitation' }).click()
  await expect(page.getByText('Invitation unavailable.', { exact: false })).toBeVisible()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true)
})
