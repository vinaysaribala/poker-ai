import { expect, test, type Page } from '@playwright/test'

async function selectSection(page: Page, label: string) {
  if ((page.viewportSize()?.width ?? 1280) < 600) {
    const selector = page.getByRole('combobox', { name: 'Game section' })
    await expect(selector).toBeVisible()
    await selector.click()
    await page.getByRole('option', { name: label, exact: true }).click()
  } else {
    await page.getByRole('tab', { name: label, exact: true }).click()
  }
}

test('records an expense and recovers an uncertain response with the same command', async ({ page, context }) => {
  await context.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await context.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: 'synthetic-owner',
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await context.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))

  const group = { id: 'group', name: 'Synthetic table' }
  const participants = [
    { id: 'payer', profileId: 'p1', displayName: 'Alex', joinOrder: 1, isHost: true },
    { id: 'other', profileId: 'p2', displayName: 'Blair', joinOrder: 2, isHost: false },
  ]
  const game = {
    id: 'game', groupId: group.id, state: 'Active', rowVersion: 1, currencyCode: 'INR',
    timeZoneId: 'UTC', startedAt: '2026-01-01T00:00:00Z', buyInAmount: 10,
    pointsPerBuyIn: 200, participants,
  }
  const attempts: Array<{ key: string; body: string }> = []
  let defaultContributorParticipantIds: string[] = []
  await context.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    if (path.endsWith('/reversals') && request.method() === 'GET') {
      return route.fulfill({ json: { version: game.rowVersion, canReverse: false, entries: [], reversals: [] } })
    }
    if (path.endsWith('/adjustments') && request.method() === 'GET') {
      return route.fulfill({ json: {
        version: game.rowVersion, canAdjust: false, discrepancy: null, totals: [], returns: [], adjustments: [],
      } })
    }
    if (path.endsWith('/access')) return route.fulfill({ json: { role: 'Organizer', allowedOperations: ['ManageExpenses'] } })
    if (path.endsWith('/profiles')) return route.fulfill({ json: [] })
    if (path.endsWith('/buy-ins')) return route.fulfill({ json: {
      version: game.rowVersion, canRecord: false, canConfigure: false, totals: [], capHalves: null,
    } })
    if (path.endsWith('/returns')) return route.fulfill({ json: {
      version: game.rowVersion, canRecord: false, totals: [],
    } })
    if (path.endsWith('/expenses/defaults') && request.method() === 'PUT') {
      defaultContributorParticipantIds =
        JSON.parse(request.postData()!).contributorParticipantIds
      game.rowVersion += 1
      return route.fulfill({ json: {
        version: game.rowVersion, contributorParticipantIds: defaultContributorParticipantIds,
        recalculatedExpenseCount: 0,
      } })
    }
    if (path.endsWith('/expenses')) {
      if (request.method() === 'POST') {
        const key = request.headers()['idempotency-key']
        const body = request.postData()!
        attempts.push({ key, body })
        if (!attempts.slice(0, -1).some(attempt => attempt.key === key))
          game.rowVersion += 1
        if (attempts.length === 1) return route.abort()
        return route.fulfill({ json: {
          entryId: 'expense', amount: '60.00', currencyCode: 'INR', version: game.rowVersion,
        } })
      }
      const expenses = attempts.length ? [{
        entryId: 'expense', payerParticipantId: 'payer', description: 'Synthetic snacks',
        category: 'Food', note: null, amount: '60.00', currencyCode: 'INR',
        contributorParticipantIds: ['payer', 'other'], recordedAt: '2026-01-01T00:00:00Z',
        usesGameDefaults: false,
        allocations: [
          { participantId: 'payer', minorUnits: 3000, amount: '30.00' },
          { participantId: 'other', minorUnits: 3000, amount: '30.00' },
        ],
      }] : []
      return route.fulfill({ json: {
        version: game.rowVersion, canManage: true, defaultContributorParticipantIds, expenses,
      } })
    }
    const json = path.endsWith('/groups/') ? [group] : path.endsWith('/games') ? [game] : game
    return route.fulfill({ json })
  })

  await page.goto('/games/immediate')
  await selectSection(page, 'Expenses')
  await page.getByRole('combobox', { name: 'Expense payer' }).click()
  await page.getByRole('option', { name: 'Alex' }).click()
  await expect(page.getByRole('checkbox', { name: 'Alex', exact: true })).toBeChecked()
  await page.getByRole('checkbox', { name: 'Blair', exact: true }).check()
  await page.getByRole('textbox', { name: 'Expense amount' }).fill('60.001')
  await page.getByRole('textbox', { name: 'Expense description' }).fill('Synthetic snacks')
  await expect(page.getByRole('button', { name: 'Record expense' })).toBeDisabled()
  await page.getByRole('textbox', { name: 'Expense amount' }).fill('60.00')
  await page.getByRole('textbox', { name: 'Expense category' }).fill('Food')
  await page.getByRole('button', { name: 'Record expense' }).click()

  await expect(page.getByRole('button', { name: 'Retry same expense' })).toBeVisible()
  await page.reload()
  await selectSection(page, 'Expenses')
  await page.getByRole('button', { name: 'Retry same expense' }).click()
  await expect(page.getByText('Recorded INR 60.00.')).toBeVisible()
  expect(attempts).toHaveLength(2)
  expect(attempts[1]).toEqual(attempts[0])
  expect(JSON.parse(attempts[0].body)).toEqual({
    amount: '60.00', description: 'Synthetic snacks', category: 'Food', note: null,
    payerParticipantId: 'payer', contributorParticipantIds: ['other'], expectedVersion: 1,
    useGameDefaults: false,
  })
  await expect(page.getByText('Contributors: Alex, Blair')).toBeVisible()
  await expect(page.getByText('Shares: Alex INR 30.00, Blair INR 30.00')).toBeVisible()
  await page.getByRole('checkbox', { name: 'Default Alex' }).check()
  await page.getByRole('button', { name: 'Save game defaults' }).click()
  await expect(page.getByRole('checkbox', { name: 'Use game defaults' })).toBeChecked()
  await expect(page.getByText('Custom split')).toBeVisible()
  await expect(page.getByText('Shares: Alex INR 30.00, Blair INR 30.00')).toBeVisible()
  await page.reload()
  await selectSection(page, 'Expenses')
  await expect(page.getByRole('button', { name: 'Retry same expense' })).toHaveCount(0)
  await expect(page.getByText('Contributors: Alex, Blair')).toBeVisible()
  await expect(page.getByText('Custom split')).toBeVisible()
})
