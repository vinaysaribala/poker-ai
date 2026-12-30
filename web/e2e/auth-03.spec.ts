import { expect, test } from '@playwright/test'

test('membership invitation and owner-approved profile claim stay separate', async ({ page }) => {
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
  let firstLogin = false
  let claimPending = false
  let profileVersion = 1
  let code: string | null = null
  const mobile = '+12025550178'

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
  await page.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function connectRealtime(_session, _group, _game, refresh) {
      await refresh(); return { setGame: async () => {}, stop: async () => {} };
    }`,
  }))
  await page.route('**/api/v1/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const groupPath = `/api/v1/groups/${groupId}`
    let response: unknown
    let status = 200
    if (path === '/api/v1/groups/') response = firstLogin ? [] : [{
      id: groupId, name: 'Synthetic invitation group', currencyCode: 'USD', timeZoneId: 'UTC',
      defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly',
      isArchived: false, settingsVersion: 1,
    }]
    else if (path.endsWith('/access')) response = {
      role: 'Owner', allowedOperations: ['ManageMembers', 'ChangeGroupSettings'],
    }
    else if (path.endsWith('/profiles')) response = [{
      id: profileId, displayName: 'Synthetic profile', isAccountless: !linked, version: profileVersion,
    }]
    else if (path === groupPath) response = {
      id: groupId, name: 'Synthetic invitation group', currencyCode: 'USD', timeZoneId: 'UTC',
      defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly',
      isArchived: false, settingsVersion: 1,
    }
    else if (path === groupPath + '/invitations' && request.method() === 'POST') {
      expect(request.postDataJSON()).toEqual({ email: null, profileId: null })
      created = true
      status = 201
      response = { id: invitationId, token, expiresAt: '2027-01-03T00:00:00Z' }
    }
    else if (path === '/api/v1/invitations/accept') {
      expect(request.postDataJSON()).toEqual({ token, claimProfile: false })
      if (consumed || revoked) { status = 404; response = {} }
      else {
        consumed = true
        pending = true
        response = { requestId, state: 'PendingApproval' }
      }
    }
    else if (path === groupPath + '/claims') {
      response = { code, requests: claimPending ? [{
        accountId: 'synthetic-applicant', requestId, expiresAt: '2027-01-01T00:00:00Z',
        candidates: [{ profileId, displayName: 'Synthetic profile', version: profileVersion }],
      }] : [] }
    }
    else if (path === groupPath + '/claims/code') {
      code = 'C'.repeat(64)
      response = { code }
    }
    else if (path === groupPath + '/claims/contacts/' + profileId) {
      expect(request.method()).toBe('PUT')
      expect(request.postDataJSON()).toEqual({ mobile, email: null, expectedVersion: 1 })
      profileVersion++
      response = true
    }
    else if (path === '/api/v1/claims/start') {
      expect(request.postDataJSON()).toEqual({ code, contact: mobile })
      response = { requestId }
    }
    else if (path === '/api/v1/claims/verify') {
      expect(request.postDataJSON()).toEqual({ requestId, token: 'synthetic-proof' })
      claimPending = true
      response = true
    }
    else if (path === groupPath + '/claims/requests/' + requestId + '/decision') {
      expect(request.postDataJSON()).toEqual({ approve: true, confirmIdentity: true, profileId, profileVersion: 2 })
      claimPending = false
      linked = true
      response = true
    }
    else if (path.endsWith(`/requests/${requestId}/decision`)) {
      expect(request.postDataJSON()).toEqual({
        approve: true, identityVerified: false, profileId: null, profileVersion: null,
      })
      pending = false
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
        profileName: null, profileId: null, profileVersion: null, expiresAt: '2027-01-10T00:00:00Z',
      }] : [],
    }
    else throw new Error(`Unexpected synthetic invitation route: ${request.method()} ${path}`)
    await route.fulfill({ status, json: response })
  })

  await page.goto('/groups')
  await expect(page.getByLabel('Optional profile claim')).toHaveCount(0)
  await page.getByRole('button', { name: 'Create local invitation' }).click()
  await expect(page.getByLabel('Single-use invitation link')).toHaveValue(new RegExp(`/invitations#${token}$`))
  const link = await page.getByLabel('Single-use invitation link').inputValue()
  await page.goto(link)
  await expect(page.getByLabel('Invitation token')).toHaveValue(token)
  expect(new URL(page.url()).hash).toBe('')
  expect(consumed).toBe(false)
  await expect(page.getByLabel('Explicitly request the profile')).toHaveCount(0)
  await page.getByRole('button', { name: 'Accept invitation' }).click()
  await expect(page.getByText('Request submitted.', { exact: false })).toBeVisible()
  expect(linked).toBe(false)

  await page.goto('/groups')
  const approve = page.getByRole('button', { name: 'Approve request' })
  await approve.click()
  await expect(page.getByText('Request approved.', { exact: true })).toBeVisible()
  expect(linked).toBe(false)
  await page.getByRole('button', { name: 'Revoke invitation' }).click()
  await expect(page.getByText('Invitation revoked.', { exact: false })).toBeVisible()
  await page.goto(link)
  await page.getByRole('button', { name: 'Accept invitation' }).click()
  await expect(page.getByText('Invitation unavailable.', { exact: false })).toBeVisible()
  await page.goto('/groups')
  await page.getByRole('button', { name: 'Manage profile claims' }).click()
  await page.getByRole('button', { name: 'Create group code' }).click()
  const groupCode = await page.getByLabel('Current group code').inputValue()
  await page.getByLabel('Unlinked profile').click()
  await page.getByRole('option', { name: `Synthetic profile (${profileId})` }).click()
  await page.getByLabel('Claim mobile').fill(mobile)
  await page.getByLabel('Replace both contacts', { exact: false }).check()
  await page.getByRole('button', { name: 'Save profile contacts' }).click()
  await expect(page.getByText(/Profile contacts updated/)).toBeVisible()

  firstLogin = true
  await page.goto('/groups')
  await expect(page.getByText('No groups yet.')).toBeVisible()
  await page.getByRole('button', { name: 'Claim a profile' }).click()
  await page.getByLabel('Group claim code').fill(groupCode)
  await page.getByLabel('Profile email or mobile').fill(mobile)
  await page.getByRole('button', { name: 'Get verification code' }).click()
  await page.getByLabel('Claim proof token').fill('synthetic-proof')
  await page.getByRole('button', { name: 'Verify and request access' }).click()
  await expect(page.getByText(/Contact verified/)).toBeVisible()
  await expect(page.getByText(/Synthetic profile/)).toHaveCount(0)
  expect(linked).toBe(false)

  firstLogin = false
  await page.goto('/groups')
  await page.getByRole('button', { name: 'Manage profile claims' }).click()
  const approveClaim = page.getByRole('button', { name: 'Approve profile claim' })
  await expect(approveClaim).toBeDisabled()
  await page.getByLabel('I confirmed the applicant', { exact: false }).check()
  await approveClaim.click()
  await expect(page.getByText('Profile claim approved.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Edit', exact: true })).toHaveCount(0)
  expect(linked).toBe(true)
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true)
})
