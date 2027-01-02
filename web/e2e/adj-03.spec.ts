import { expect, test, type Page } from '@playwright/test'

declare global {
  interface Window {
    releaseReversalLock?: () => void
    heldReversalLock?: Promise<void>
  }
}

async function selectReversals(page: Page) {
  if ((page.viewportSize()?.width ?? 1280) < 600) {
    await page.getByRole('combobox', { name: 'Game section' }).click()
    await page.getByRole('option', { name: 'Reversals', exact: true }).click()
  } else {
    await page.getByRole('tab', { name: 'Reversals', exact: true }).click()
  }
}

test('adjustment-only organizer recovers an uncertain reversal after reload', async ({ page, context }) => {
  await context.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await context.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: 'synthetic-organizer',
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await context.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))

  const group = { id: 'group', name: 'Synthetic table' }
  const participant = { id: 'player', profileId: 'profile', displayName: 'Alex', joinOrder: 1, isHost: true }
  const game = {
    id: 'game', groupId: group.id, state: 'Active', rowVersion: 1, currencyCode: 'USD',
    timeZoneId: 'UTC', startedAt: '2026-01-01T00:00:00Z', buyInAmount: 10,
    pointsPerBuyIn: 200, participants: [participant],
  }
  const attempts: Array<{ key: string; body: string }> = []
  await context.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    if (path.endsWith('/access')) return route.fulfill({
      json: { role: 'Organizer', allowedOperations: ['MakeFinancialAdjustments'] },
    })
    if (path.endsWith('/profiles')) return route.fulfill({ json: [] })
    if (path.endsWith('/returns')) return route.fulfill({ json: {
      version: game.rowVersion, canRecord: false,
      totals: [{ participantId: participant.id, hasRecordedReturn: true, points: 200,
        buyInUnits: '1', isApproximate: false }],
    } })
    if (path.endsWith('/buy-ins')) return route.fulfill({ json: {
      version: game.rowVersion, canRecord: false, canConfigure: false, capHalves: 8,
      totals: [{ participantId: participant.id, halves: 2, points: 200, amount: '10.00' }],
    } })
    if (path.endsWith('/expenses')) return route.fulfill({ json: {
      version: game.rowVersion, canManage: false, defaultContributorParticipantIds: [], expenses: [],
    } })
    if (path.endsWith('/adjustments')) return route.fulfill({ json: {
      version: game.rowVersion, canAdjust: true, discrepancy: null, totals: [], returns: [], adjustments: [],
    } })
    if (path.endsWith('/reversals') && request.method() === 'POST') {
      attempts.push({ key: request.headers()['idempotency-key'], body: request.postData()! })
      if (attempts.length === 1) {
        game.rowVersion = 2
        return route.abort()
      }
      if (attempts.length === 2) return route.fulfill({ status: 403 })
      return route.fulfill({ json: {
        originalEntryId: 'adjustment', reversalEntryIds: ['marker'], reason: 'Synthetic correction', version: 2,
      } })
    }
    if (path.endsWith('/reversals')) return route.fulfill({ json: {
      version: game.rowVersion, canReverse: true,
      entries: game.rowVersion === 1 ? [
        { entryId: 'adjustment', participantId: participant.id, entryType: 'Adjustment',
          pointQuantity: -5, minorUnitAmount: 0, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true },
        { entryId: 'buy-in', participantId: participant.id, entryType: 'BuyIn',
          pointQuantity: 200, minorUnitAmount: 1000, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z', canReverse: false },
      ] : [],
      reversals: game.rowVersion === 1 ? [] : [{
        originalEntryId: 'adjustment', reversalEntryId: 'marker', originalEntryType: 'Adjustment',
        reason: 'Synthetic correction', actorAccountId: 'synthetic-organizer', recordedAt: '2026-01-01T12:00:00Z',
      }],
    } })
    const json = path.endsWith('/groups/') ? [group] : path.endsWith('/games') ? [game] : game
    return route.fulfill({ json })
  })

  await page.goto('/games/immediate')
  await selectReversals(page)
  await page.getByRole('combobox', { name: 'Participant' }).click()
  await page.getByRole('option', { name: 'Alex' }).click()
  await page.getByRole('combobox', { name: 'Original entry' }).click()
  await expect(page.getByRole('option', { name: /BuyIn/ })).toHaveCount(0)
  await page.getByRole('option', { name: /Adjustment/ }).click()
  await page.getByRole('textbox', { name: 'Reason' }).fill('Synthetic correction')
  await page.getByRole('button', { name: 'Reverse entry' }).click()
  await expect(page.getByText(/may have been saved/)).toBeVisible()
  await page.reload()
  await selectReversals(page)
  await page.getByRole('button', { name: 'Retry same reversal' }).click()
  await expect(page.getByText('Reversal access unavailable.')).toBeVisible()
  await page.reload()
  await selectReversals(page)
  await page.getByRole('button', { name: 'Retry same reversal' }).click()
  await expect(page.getByText(/draft settlement previews were invalidated/)).toBeVisible()
  expect(attempts).toHaveLength(3)
  expect(attempts[1]).toEqual(attempts[0])
  expect(attempts[2]).toEqual(attempts[0])
  await page.reload()
  await selectReversals(page)
  await expect(page.getByRole('button', { name: 'Retry same reversal' })).toHaveCount(0)
})

test('cancels a queued retry when its game and account context changes', async ({ page, context }) => {
  await page.addInitScript(() => { Object.assign(window, { reversalActor: 'synthetic-organizer' }) })
  await context.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await context.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, get accountKey() { return window.reversalActor },
        getAccessToken: async () => 'token-' + window.reversalActor,
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await context.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))
  const participant = { id: 'player', profileId: 'profile', displayName: 'Alex', joinOrder: 1, isHost: true }
  const first = {
    id: 'game-a', groupId: 'group', state: 'Active', rowVersion: 1, currencyCode: 'USD',
    timeZoneId: 'UTC', startedAt: '2026-01-01T00:00:00Z', buyInAmount: 10,
    pointsPerBuyIn: 200, participants: [participant],
  }
  const second = { ...first, id: 'game-b', currencyCode: 'INR' }
  const posts: string[] = []
  await context.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const selected = path.includes('game-b') ? second : first
    if (path.endsWith('/access')) return route.fulfill({
      json: { role: 'Organizer', allowedOperations: ['MakeFinancialAdjustments'] },
    })
    if (path.endsWith('/profiles')) return route.fulfill({ json: [] })
    if (path.endsWith('/games')) return route.fulfill({ json: [first, second] })
    if (path.endsWith('/reversals') && request.method() === 'POST') {
      posts.push(request.headers().authorization)
      return route.fulfill({ json: { version: 2 } })
    }
    if (path.endsWith('/reversals')) return route.fulfill({ json: {
      version: 1, canReverse: true, entries: [], reversals: [],
    } })
    if (path.endsWith('/adjustments')) return route.fulfill({ json: {
      version: 1, canAdjust: true, discrepancy: null, totals: [], returns: [], adjustments: [],
    } })
    if (path.endsWith('/expenses')) return route.fulfill({ json: {
      version: 1, canManage: false, defaultContributorParticipantIds: [], expenses: [],
    } })
    if (path.endsWith('/buy-ins')) return route.fulfill({ json: {
      version: 1, canRecord: false, canConfigure: false, capHalves: 8, totals: [],
    } })
    if (path.endsWith('/returns')) return route.fulfill({ json: {
      version: 1, canRecord: false, totals: [],
    } })
    if (path.endsWith('/groups/')) return route.fulfill({ json: [{ id: 'group', name: 'Synthetic table' }] })
    return route.fulfill({ json: selected })
  })

  await page.goto('/games/immediate')
  await selectReversals(page)
  const scope = 'poker.pending-reversal:' + JSON.stringify(['synthetic-organizer', 'group', 'game-a'])
  const saved = JSON.stringify({
    key: 'saved-key', entryType: 'Adjustment',
    body: { participantId: 'player', originalEntryId: 'adjustment', expectedVersion: 1, reason: 'Saved' },
  })
  await page.evaluate(async ({ scope, saved }) => {
    localStorage.setItem(scope, saved)
    window.dispatchEvent(new StorageEvent('storage', { key: scope, newValue: saved }))
    let acquired!: () => void
    const ready = new Promise<void>(resolve => { acquired = resolve })
    window.heldReversalLock = navigator.locks.request(scope, () => {
      acquired()
      return new Promise<void>(resolve => { window.releaseReversalLock = resolve })
    })
    await ready
  }, { scope, saved })
  const retry = page.getByRole('button', { name: 'Retry same reversal' })
  await retry.click()
  await expect(retry).toBeDisabled()
  await page.getByRole('combobox', { name: 'Game', exact: true }).click()
  await page.getByRole('option', { name: /INR/ }).click()
  await page.evaluate(async scope => {
    Object.assign(window, { reversalActor: 'different-organizer' })
    if (!window.releaseReversalLock || !window.heldReversalLock)
      throw new Error('Reversal lock was not acquired.')
    window.releaseReversalLock()
    await window.heldReversalLock
    await navigator.locks.request(scope, () => {})
  }, scope)
  expect(posts).toEqual([])
  expect(await page.evaluate(scope => localStorage.getItem(scope), scope)).toBe(saved)
})
