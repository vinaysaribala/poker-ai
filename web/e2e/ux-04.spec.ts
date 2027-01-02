import { expect, test } from '@playwright/test'
import type { components } from '../../contracts/generated/poker-api-v1'

const viewports = [
  { width: 360, height: 800 },
  { width: 768, height: 1024 },
  { width: 1280, height: 800 },
]

test('game sections preserve drafts, refresh expense reversals and isolate contexts', async ({ page }, testInfo) => {
  test.setTimeout(120_000)
  let actor = 'synthetic-organizer'
  await page.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await page.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: '${actor}',
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))
  await page.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))

  const alphaId = 'group-alpha'
  const betaId = 'group-beta'
  const firstGame = {
    id: 'game-alpha-1', groupId: alphaId, currencyCode: 'USD', timeZoneId: 'UTC',
    buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
    startedAt: '2026-01-01T12:00:00Z', endedAt: null, rowVersion: 1,
    participants: [{ id: 'alex-id', profileId: 'alex-profile', displayName: 'Alex', joinOrder: 1, isHost: true }],
  }
  const secondGame = {
    ...firstGame, id: 'game-alpha-2', currencyCode: 'INR',
    participants: [{ id: 'sam-id', profileId: 'sam-profile', displayName: 'Sam', joinOrder: 1, isHost: true }],
  }
  const betaGame = {
    ...secondGame, id: 'game-beta-1', groupId: betaId, currencyCode: 'USD',
    participants: [{ id: 'blair-id', profileId: 'blair-profile', displayName: 'Blair', joinOrder: 1, isHost: true }],
  }
  const gamesByGroup = new Map([
    [alphaId, [firstGame, secondGame]],
    [betaId, [betaGame]],
  ])
  let activeExpense = true
  let expenseAccess: 'available' | 'transient' | 'not-visible' = 'available'
  let expenseAttempts = 0
  let reversalRecorded = false
  let restrictedHistory: Promise<void> = Promise.resolve()
  let purchaseAttempts = 0
  const writes: string[] = []

  await page.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    const method = request.method()
    const game = [firstGame, secondGame, betaGame].find(item => path.includes(item.id))

    if (path.endsWith('/api/v1/groups/') && method === 'GET') {
      await route.fulfill({ json: [
        { id: alphaId, name: 'Alpha', currencyCode: 'USD', timeZoneId: 'UTC', defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly', isArchived: false, settingsVersion: 1 },
        { id: betaId, name: 'Beta', currencyCode: 'USD', timeZoneId: 'UTC', defaultBuyInAmount: 10, defaultPointsPerBuyIn: 200, playerEntryMode: 'OrganizerOnly', isArchived: false, settingsVersion: 1 },
      ] })
      return
    }
    if (path.endsWith('/access')) return route.fulfill({
      json: { role: 'Organizer', allowedOperations: ['CreateGames', 'AddPlayersToGames', 'FinalizeSettlements'] },
    })
    if (path.endsWith('/profiles') && method === 'GET') {
      await route.fulfill({ json: [] })
      return
    }
    if (path.endsWith('/games') && method === 'GET') {
      const groupId = path.split('/').slice(-2, -1)[0]
      await route.fulfill({ json: gamesByGroup.get(groupId) ?? [] })
      return
    }
    if (path.endsWith('/reversals') && method === 'GET') {
      if (game?.id === secondGame.id) {
        await restrictedHistory
        await route.fulfill({ status: 404 })
        return
      }
      const ledger: components['schemas']['ReversalLedger'] = {
        version: game?.rowVersion ?? 1,
        canReverse: game?.id === firstGame.id && !reversalRecorded,
        entries: game?.id === firstGame.id && !reversalRecorded ? [{
          entryId: 'expense-entry', participantId: 'alex-id', entryType: 'Expense',
          pointQuantity: 100, minorUnitAmount: 500, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:10:00Z', canReverse: true,
        }] : [],
        reversals: reversalRecorded ? [{
          originalEntryId: 'expense-entry', reversalEntryId: 'reversal-entry',
          originalEntryType: 'Expense', reason: 'Synthetic correction',
          actorAccountId: 'synthetic-organizer', recordedAt: '2026-01-01T12:10:00Z',
        }] : [],
      }
      await route.fulfill({ json: ledger })
      return
    }
    if (path.endsWith('/reversals') && method === 'POST') {
      writes.push('reversal')
      reversalRecorded = true
      activeExpense = false
      firstGame.rowVersion = 2
      expenseAccess = 'available'
      await route.fulfill({ json: { version: firstGame.rowVersion } })
      return
    }
    if (path.endsWith('/returns') && method === 'GET') {
      await route.fulfill({ json: {
        version: game?.rowVersion ?? 1, canRecord: true,
        totals: game?.participants.map(person => ({
          participantId: person.id, hasRecordedReturn: false, points: 0,
          buyInUnits: '0', isApproximate: false,
        })) ?? [],
      } })
      return
    }
    if (path.endsWith('/adjustments') && method === 'GET') {
      await route.fulfill({ json: {
        version: game?.rowVersion ?? 1, canAdjust: true, discrepancy: null,
        totals: game?.participants.map(person => ({
          participantId: person.id, hasReturn: false, issuedPoints: 200, returnedPoints: 0,
          originalResult: null, activeAdjustments: 0, correctedResult: null,
        })) ?? [],
        returns: [], adjustments: [],
      } })
      return
    }
    if (path.endsWith('/buy-ins') && method === 'GET') {
      await route.fulfill({ json: {
        version: game?.rowVersion ?? 1, canRecord: true, canConfigure: false, capHalves: 8,
        totals: game?.participants.map(person => ({
          participantId: person.id, halves: 2, points: 200, amount: '10.00',
        })) ?? [],
      } })
      return
    }
    if (path.endsWith('/buy-ins') && method === 'POST') {
      writes.push('buy-in')
      purchaseAttempts += 1
      await route.abort()
      return
    }
    if (path.endsWith('/expenses') && method === 'GET') {
      if (expenseAccess === 'not-visible') {
        await route.fulfill({ status: 404 })
        return
      }
      if (expenseAccess === 'transient') {
        await route.fulfill({ status: 503 })
        return
      }
      await route.fulfill({ json: {
        version: game?.rowVersion ?? 1,
        canManage: true,
        defaultContributorParticipantIds: [],
        expenses: activeExpense && game?.id === firstGame.id ? [{
          entryId: 'expense-entry', description: 'Synthetic dinner', currencyCode: 'USD',
          amount: '5.00', payerParticipantId: 'alex-id', contributorParticipantIds: ['alex-id'],
          category: null, note: null, usesGameDefaults: false,
          allocations: [{ participantId: 'alex-id', minorUnits: 500, amount: '5.00' }],
        }] : [],
      } })
      return
    }
    if (path.endsWith('/expenses') && method === 'POST') {
      writes.push('expense')
      expenseAttempts += 1
      if (expenseAttempts === 1) {
        firstGame.rowVersion = 3
        await route.abort()
      } else {
        await route.fulfill({ json: {
          entryId: 'pending-expense', amount: '5.00', currencyCode: 'USD', version: 4,
        } })
      }
      return
    }
    if (game && path.endsWith(`/games/${game.id}`) && method === 'GET') {
      await route.fulfill({ json: game })
      return
    }
    if (game) {
      await route.fulfill({ json: game })
      return
    }
    await route.fulfill({ json: {} })
  })

  async function selectSection(label: string, width: number) {
    if (width < 600) {
      const selector = page.getByRole('combobox', { name: 'Game section' })
      await selector.click()
      await page.getByRole('option', { name: label, exact: true }).click()
    } else {
      await page.getByRole('tab', { name: label, exact: true }).click()
    }
  }

  async function expectPlayersSelected(width: number) {
    if (width < 600) {
      await expect(page.getByRole('combobox', { name: 'Game section' })).toHaveText('Players')
    } else {
      await expect(page.getByRole('tab', { name: 'Players' })).toHaveAttribute('aria-selected', 'true')
    }
  }

  for (const viewport of viewports) {
    actor = 'synthetic-organizer'
    activeExpense = true
    expenseAccess = 'available'
    expenseAttempts = 0
    reversalRecorded = false
    purchaseAttempts = 0
    writes.length = 0
    firstGame.rowVersion = 1
    await page.setViewportSize(viewport)
    await page.goto('/games/immediate')
    await expect(page.getByRole('heading', { name: 'Active · USD 10/200 points' })).toBeVisible()

    if (viewport.width >= 600) {
      const players = page.getByRole('tab', { name: 'Players' })
      await players.focus()
      await page.keyboard.press('ArrowRight')
      const buyInsTab = page.getByRole('tab', { name: 'Buy-ins' })
      await expect(buyInsTab).toHaveAttribute('aria-selected', 'true')
      await expect(buyInsTab).toHaveClass(/Mui-focusVisible/)
    } else {
      await expect(page.getByRole('combobox', { name: 'Game section' })).toBeVisible()
      await selectSection('Buy-ins', viewport.width)
    }

    await expect(page.locator('#game-panel-buy-ins')).toBeVisible()
    await expect(page.locator('#game-panel-players')).toBeHidden()
    const buyInInput = page.getByRole('textbox', { name: 'Buy-ins for Alex' })
    await expect(buyInInput).toBeVisible()
    await buyInInput.fill('0.5')
    expect(writes).toHaveLength(0)
    await selectSection('Returns', viewport.width)
    await expect(page.locator('#game-panel-returns')).toBeVisible()
    await selectSection('Buy-ins', viewport.width)
    await expect(buyInInput).toHaveValue('0.5')

    await buyInInput.fill('0.25')
    await page.getByRole('button', { name: 'Record buy-in' }).click()
    const validationError = page.getByText('Enter 0.5 to 1,000 buy-ins in half increments.')
    await expect(validationError).toBeVisible()
    expect(writes).toHaveLength(0)
    await selectSection('Returns', viewport.width)
    await selectSection('Buy-ins', viewport.width)
    await expect(buyInInput).toHaveValue('0.25')
    await expect(validationError).toBeVisible()
    await buyInInput.fill('0.5')

    await page.getByRole('button', { name: 'Record buy-in' }).click()
    const retryPurchase = page.getByRole('button', { name: 'Retry same purchase' })
    await expect(retryPurchase).toBeVisible()
    expect(purchaseAttempts).toBe(1)
    await selectSection('Returns', viewport.width)
    await selectSection('Buy-ins', viewport.width)
    await expect(retryPurchase).toBeVisible()

    await selectSection('Expenses', viewport.width)
    await expect(page.getByText('Synthetic dinner')).toBeVisible()
    await selectSection('Reversals', viewport.width)
    await page.getByRole('combobox', { name: 'Participant' }).click()
    await page.getByRole('option', { name: 'Alex' }).click()
    await page.getByRole('combobox', { name: 'Original entry' }).click()
    await page.getByRole('option', { name: /Alex · Expense/ }).click()
    await page.getByRole('textbox', { name: 'Reason' }).fill('Synthetic correction')
    await page.getByRole('button', { name: 'Reverse entry' }).click()
    await expect(page.getByText(/Reversal recorded/)).toBeVisible()
    await selectSection('Expenses', viewport.width)
    await expect(page.getByText('Synthetic dinner')).toHaveCount(0)

    const gamePicker = page.getByRole('combobox', { name: 'Game', exact: true })
    let denyHistory!: () => void
    restrictedHistory = new Promise<void>(resolve => { denyHistory = resolve })
    await gamePicker.click()
    await page.getByRole('option', { name: /INR/ }).click()
    await expect(page.getByRole('heading', { name: /Active · INR 10\/200 points/ })).toBeVisible()
    await expectPlayersSelected(viewport.width)
    await selectSection('Reversals', viewport.width)
    denyHistory()
    await expectPlayersSelected(viewport.width)
    await expect(page.getByText('Reversal history could not be loaded.')).toHaveCount(0)
    if (viewport.width < 600) {
      const selector = page.getByRole('combobox', { name: 'Game section' })
      await expect(selector).toBeFocused()
      await selector.click()
      await expect(page.getByRole('option', { name: 'Reversals' })).toHaveCount(0)
      await page.keyboard.press('Escape')
    } else {
      await expect(page.getByRole('tab', { name: 'Players' })).toBeFocused()
      await expect(page.getByRole('tab', { name: 'Reversals' })).toHaveCount(0)
    }
    await selectSection('Buy-ins', viewport.width)
    await expect(page.getByRole('textbox', { name: 'Buy-ins for Sam' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Retry same purchase' })).toHaveCount(0)

    await page.getByRole('combobox', { name: 'Group', exact: true }).click()
    await page.getByRole('option', { name: 'Beta' }).click()
    await expectPlayersSelected(viewport.width)
    await selectSection('Buy-ins', viewport.width)
    await expect(page.getByRole('textbox', { name: 'Buy-ins for Blair' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Retry same purchase' })).toHaveCount(0)

    await page.getByRole('combobox', { name: 'Group', exact: true }).click()
    await page.getByRole('option', { name: 'Alpha' }).click()
    await selectSection('Buy-ins', viewport.width)
    await expect(page.getByRole('button', { name: 'Retry same purchase' })).toHaveCount(1)

    await selectSection('Expenses', viewport.width)
    await page.getByRole('combobox', { name: 'Expense payer' }).click()
    await page.getByRole('option', { name: 'Alex' }).click()
    await page.getByRole('checkbox', { name: 'Alex', exact: true }).check()
    await page.getByRole('textbox', { name: 'Expense amount' }).fill('5.00')
    await page.getByRole('textbox', { name: 'Expense description' }).fill('Synthetic pending dinner')
    expenseAccess = 'transient'
    await page.getByRole('button', { name: 'Record expense' }).click()
    await expect(page.getByRole('button', { name: 'Refresh' })).toBeVisible()
    expect(expenseAttempts).toBe(1)
    // A pending command is retained, but retry requires fresh write permission.
    await expect(page.getByRole('button', { name: 'Retry same expense' })).toHaveCount(0)
    expenseAccess = 'not-visible'
    await page.getByRole('button', { name: 'Refresh' }).click()
    if (viewport.width >= 600)
      await expect(page.getByRole('tab', { name: 'Expenses' })).toHaveCount(0)
    await expectPlayersSelected(viewport.width)
    if (viewport.width < 600) {
      const sectionSelector = page.getByRole('combobox', { name: 'Game section' })
      await expect(sectionSelector).toBeFocused()
      await sectionSelector.click()
      await expect(page.getByRole('option', { name: 'Expenses', exact: true })).toHaveCount(0)
      await page.keyboard.press('Escape')
    } else {
      await expect(page.getByRole('tab', { name: 'Players' })).toBeFocused()
      await expect(page.getByRole('tab', { name: 'Expenses' })).toHaveCount(0)
    }
    await expect(page.locator('#game-panel-expenses')).toBeHidden()
    const retainedRetry = page.locator('#game-panel-expenses button')
      .filter({ hasText: 'Retry same expense' })
    await expect(retainedRetry).toHaveCount(0)
    expect(await page.evaluate(key => localStorage.getItem(key),
      `poker.pending-expense:${JSON.stringify(['synthetic-organizer', alphaId, firstGame.id])}`)).toBeTruthy()

    expenseAccess = 'available'
    await page.reload({ waitUntil: 'domcontentloaded' })
    await selectSection('Expenses', viewport.width)
    await expect(page.getByRole('button', { name: 'Retry same expense' })).toBeVisible()
    expect(expenseAttempts).toBe(1)

    actor = 'another-synthetic-organizer'
    await page.reload({ waitUntil: 'domcontentloaded' })
    await expect(page.getByRole('heading', { name: 'Active · USD 10/200 points' })).toBeVisible()
    await expectPlayersSelected(viewport.width)
    await selectSection('Buy-ins', viewport.width)
    await expect(page.getByRole('button', { name: 'Retry same purchase' })).toHaveCount(0)

    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true)
    await page.screenshot({
      path: testInfo.outputPath(`ux-04-${viewport.width}.png`),
      fullPage: true,
    })
    await page.evaluate(key => localStorage.removeItem(key),
      `poker.pending-buy-in:${JSON.stringify(['synthetic-organizer', alphaId, firstGame.id])}`)
    await page.evaluate(key => localStorage.removeItem(key),
      `poker.pending-expense:${JSON.stringify(['synthetic-organizer', alphaId, firstGame.id])}`)
    actor = 'synthetic-organizer'
  }
})
