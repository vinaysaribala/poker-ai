import { expect, test } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import type { Page, TestInfo } from '@playwright/test'

const viewports = [
  { name: 'narrow', width: 320, height: 720 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1280, height: 800 },
]

async function mockConnectedRealtime(page: Page) {
  await page.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))
}

test('synthetic application prototype is keyboard and narrow-screen usable', async ({
  page,
}) => {
  await page.goto('/')

  await expect(
    page.getByRole('heading', { name: 'Poker AI' }),
  ).toBeVisible()
  await expect(
    page.getByRole('heading', { name: 'Friday Night' }),
  ).toBeVisible()

  await page.getByRole('link', { name: 'Open immediate game' }).click()
  await expect(
    page.getByRole('heading', { name: 'Friday Night · Immediate game' }),
  ).toBeVisible()

  await expect(page.getByRole('combobox', { name: 'Group', exact: true })).toBeVisible()
  const group = page.getByRole('combobox', { name: 'Group', exact: true })
  await group.focus()
  await expect(group).toBeFocused()
  await page.keyboard.press('Enter')
  await page.keyboard.press('Escape')
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  ).toBe(true)

  const accessibility = await new AxeBuilder({ page }).analyze()
  expect(accessibility.violations).toEqual([])
})

test('signed-in synthetic lifecycle creates, adds, ends and persists a game', async ({ page }) => {
  await mockConnectedRealtime(page)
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

  let game: unknown = null
  let nextParticipantId = 1
  let nextJoinOrder = 1
  const group = {
    id: '11111111-1111-1111-1111-111111111111',
    name: 'Friday Night',
    currencyCode: 'USD',
    timeZoneId: 'UTC',
    defaultBuyInAmount: 10,
    defaultPointsPerBuyIn: 200,
    playerEntryMode: 'OrganizerOnly',
    isArchived: false,
    settingsVersion: 1,
  }
  const profiles = [
    { id: '22222222-2222-2222-2222-222222222222', displayName: 'Alex', isAccountless: true, version: 1 },
    { id: '33333333-3333-3333-3333-333333333333', displayName: 'Sam', isAccountless: true, version: 1 },
  ]

  await page.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const method = request.method()
    let response: unknown = []
    if (path.endsWith('/api/v1/groups/') && method === 'GET') response = [group]
    else if (path.endsWith('/access')) response = {
      role: 'Owner', allowedOperations: ['CreateGames', 'AddPlayersToGames', 'FinalizeSettlements', 'ReopenSettledGames', 'ArchiveOrDeleteEligibleGames'],
    }
    else if (path.endsWith('/profiles') && method === 'GET') response = profiles
    else if (path.endsWith('/reversals') && method === 'GET') {
      const current = game as { rowVersion: number } | null
      response = { version: current?.rowVersion ?? 1, canReverse: false, entries: [], reversals: [] }
    }
    else if (path.endsWith('/adjustments') && method === 'GET') {
      const current = game as { rowVersion: number } | null
      response = {
        version: current?.rowVersion ?? 1, canAdjust: false, discrepancy: null,
        totals: [], returns: [], adjustments: [],
      }
    }
    else if (path.endsWith('/games') && method === 'GET') response = game ? [game] : []
    else if (path.endsWith('/games') && method === 'POST') {
      game = {
        id: '44444444-4444-4444-4444-444444444444',
        groupId: group.id,
        currencyCode: 'USD',
        timeZoneId: 'UTC',
        buyInAmount: 10,
        pointsPerBuyIn: 200,
        state: 'Active',
        startedAt: '2026-01-01T12:00:00Z',
        endedAt: null,
        rowVersion: 1,
        participants: [],
      }
      response = game
    } else if (path.endsWith('/returns') && method === 'GET') {
      const current = game as {
        rowVersion: number
        participants: Array<{ id: string }>
      } | null
      response = {
        version: current?.rowVersion ?? 1,
        canRecord: true,
        totals: current?.participants.map(participant => ({
          participantId: participant.id,
          hasRecordedReturn: false,
          points: 0,
          buyInUnits: '0',
          isApproximate: false,
        })) ?? [],
      }
    } else if (path.endsWith('/participants') && method === 'POST') {
      const body = request.postDataJSON() as { profileId: string; isHost: boolean; expectedVersion: number }
      const profile = profiles.find(item => item.id === body.profileId)!
      const current = game as {
        rowVersion: number
        participants: Array<{ id: string; profileId: string; displayName: string; joinOrder: number; isHost: boolean }>
      }
      current.rowVersion += 1
      current.participants = [...current.participants, {
        id: `55555555-5555-5555-5555-${String(nextParticipantId++).padStart(12, '0')}`,
        profileId: profile.id,
        displayName: profile.displayName,
        joinOrder: nextJoinOrder++,
        isHost: body.isHost,
      }]
      response = game
    } else if (path.includes('/participants/') && method === 'DELETE') {
      const current = game as {
        rowVersion: number
        participants: Array<{ id: string; profileId: string; displayName: string; joinOrder: number; isHost: boolean }>
      }
      const participantId = path.split('/').pop()
      current.rowVersion += 1
      current.participants = current.participants.filter(item => item.id !== participantId)
      response = game
    } else if (path.endsWith('/transitions') && method === 'POST') {
      const body = request.postDataJSON() as { operation: string; expectedVersion: number }
      const current = game as { state: string; rowVersion: number; endedAt: string | null }
      if (body.operation === 'end') {
        current.state = 'Finalized'
        current.rowVersion += 1
        current.endedAt = '2026-01-01T13:00:00Z'
      }
      response = game
    } else {
      response = game ?? {}
    }
    await route.fulfill({ json: response })
  })

  await page.goto('/games/immediate')
  await page.getByRole('button', { name: 'Create immediate game' }).click()
  await expect(page.getByRole('heading', { name: 'Friday Night · Immediate game' })).toBeVisible()
  await page.getByRole('combobox', { name: 'Profile' }).click()
  await page.getByRole('option', { name: 'Alex' }).click()
  await page.getByRole('checkbox', { name: 'Make this participant the host' }).check()
  await page.getByRole('button', { name: 'Add participant' }).click()
  await expect(page.getByRole('cell', { name: 'Alex', exact: true })).toBeVisible()

  await page.getByRole('combobox', { name: 'Profile' }).click()
  await expect(page.getByRole('option', { name: 'Alex' })).toHaveCount(0)
  await page.getByRole('option', { name: 'Sam' }).click({ force: true })
  await page.getByRole('button', { name: 'Add participant' }).click()
  await expect(page.getByRole('cell', { name: 'Sam', exact: true })).toBeVisible()

  await expect(page.getByRole('combobox', { name: 'Profile' })).toBeDisabled()
  await expect(page.getByText('All group profiles are already in this game')).toBeVisible()
  const alexRow = page.getByRole('row').filter({ hasText: 'Alex' })
  await alexRow.getByRole('button', { name: 'Remove' }).click()
  await expect(page.getByRole('combobox', { name: 'Profile' })).toBeEnabled()
  await page.getByRole('combobox', { name: 'Profile' }).click()
  await expect(page.getByRole('option', { name: 'Alex' })).toBeVisible()
  await page.getByRole('option', { name: 'Alex' }).click({ force: true })
  await page.getByRole('button', { name: 'Add participant' }).click()
  await expect(page.getByRole('cell', { name: 'Alex', exact: true })).toBeVisible()

  await page.getByRole('button', { name: 'End game' }).click()
  await expect(page.getByRole('dialog', { name: 'End this game?' })).toBeVisible()
  await page.getByRole('button', { name: 'Confirm' }).click()
  await expect(page.getByRole('heading', { name: 'Finalized · USD 10/200 points' })).toBeVisible()

  await page.reload()
  await expect(page.getByRole('heading', { name: 'Finalized · USD 10/200 points' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Alex' })).toBeVisible()
  await expect(page.getByRole('row').filter({ hasText: 'Sam' })).toBeVisible()
})

test('scope switch cancels pending busy state and permits a new beta operation', async ({ page }) => {
  await mockConnectedRealtime(page)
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

  const alphaId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
  const betaId = 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb'
  let releaseAlphaCreate: (() => void) | null = null
  const alphaCreateGate = new Promise<void>(resolve => { releaseAlphaCreate = resolve })
  let betaCreated = false

  await page.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    if (path.endsWith('/api/v1/groups/') && request.method() === 'GET') {
      await route.fulfill({ json: [
        { id: alphaId, name: 'Alpha', currencyCode: 'USD', timeZoneId: 'UTC', defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly', isArchived: false, settingsVersion: 1 },
        { id: betaId, name: 'Beta', currencyCode: 'INR', timeZoneId: 'Asia/Kolkata', defaultBuyInAmount: 500, defaultPointsPerBuyIn: 1000, playerEntryMode: 'OrganizerOnly', isArchived: false, settingsVersion: 1 },
      ] })
      return
    }
    if (path.endsWith('/access')) return route.fulfill({ json: { role: 'Owner', allowedOperations: ['CreateGames'] } })
    if (path.endsWith('/profiles') && request.method() === 'GET') {
      await route.fulfill({ json: [] })
      return
    }
    if (path.endsWith('/games') && request.method() === 'GET') {
      await route.fulfill({ json: [] })
      return
    }
    if (path.endsWith('/reversals') && request.method() === 'GET') {
      return route.fulfill({ json: { version: 1, canReverse: false, entries: [], reversals: [] } })
    }
    if (path.endsWith('/adjustments') && request.method() === 'GET') {
      return route.fulfill({ json: {
        version: 1, canAdjust: false, discrepancy: null, totals: [], returns: [], adjustments: [],
      } })
    }
    if (path.endsWith('/returns') && request.method() === 'GET') {
      await route.fulfill({ json: { version: 1, canRecord: true, totals: [] } })
      return
    }
    if (path.includes(alphaId) && path.endsWith('/games') && request.method() === 'POST') {
      await alphaCreateGate
      await route.fulfill({ status: 409, json: {} })
      return
    }
    if (path.includes(betaId) && path.endsWith('/games') && request.method() === 'POST') {
      betaCreated = true
      await route.fulfill({
        status: 201,
        json: {
          id: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
          groupId: betaId,
          currencyCode: 'INR',
          timeZoneId: 'Asia/Kolkata',
          buyInAmount: 500,
          pointsPerBuyIn: 1000,
          state: 'Active',
          startedAt: '2026-01-01T12:00:00Z',
          endedAt: null,
          rowVersion: 1,
          participants: [],
        },
      })
      return
    }
    await route.fulfill({ json: {} })
  })

  await page.goto('/games/immediate')
  await page.getByRole('combobox', { name: 'Group', exact: true }).click()
  await page.getByRole('option', { name: 'Alpha' }).click()
  await page.getByRole('button', { name: 'Create immediate game' }).click()
  await page.getByRole('combobox', { name: 'Group', exact: true }).click()
  await page.getByRole('option', { name: 'Beta' }).click()
  await expect(page.getByRole('button', { name: 'Create immediate game' })).toBeEnabled()
  await page.getByRole('button', { name: 'Create immediate game' }).click()
  await expect(page.getByText(/Active · INR 500/)).toBeVisible()
  expect(betaCreated).toBe(true)
  releaseAlphaCreate?.()
})

for (const viewport of viewports) {
  test(`viewport baseline: ${viewport.name}`, async ({ page }, testInfo: TestInfo) => {
    await page.setViewportSize({
      width: viewport.width,
      height: viewport.height,
    })
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await page.goto('/')

    await page.goto('/games/immediate')
    const group = page.getByRole('combobox', { name: 'Group', exact: true })
    await group.focus()
    await expect(group).toBeFocused()
    const openAccessibility = await new AxeBuilder({ page }).analyze()
    expect(openAccessibility.violations).toEqual([])

    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true)

    await page.screenshot({
      path: testInfo.outputPath(
        `${viewport.name}-${viewport.width}x${viewport.height}.png`,
      ),
      fullPage: true,
      animations: 'disabled',
    })
  })
}
