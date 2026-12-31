import { expect, test, type Page } from '@playwright/test'

async function selectAdjustments(page: Page) {
  if ((page.viewportSize()?.width ?? 1280) < 600) {
    await page.getByRole('combobox', { name: 'Game section' }).click()
    await page.getByRole('option', { name: 'Adjustments', exact: true }).click()
  } else {
    await page.getByRole('tab', { name: 'Adjustments', exact: true }).click()
  }
}

for (const kind of ['manual', 'auto'] as const) {
  test(`recovers a definitively uncommitted ${kind} adjustment across reload`, async ({ page, context }) => {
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

    const participants = [
      { id: 'player-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: true },
      { id: 'player-2', profileId: 'profile-2', displayName: 'Blair', joinOrder: 2, isHost: false },
    ]
    const group = { id: 'group', name: 'Synthetic table' }
    const game = {
      id: 'game', groupId: group.id, state: 'Active', rowVersion: 1, currencyCode: 'USD',
      timeZoneId: 'UTC', startedAt: '2026-01-01T00:00:00Z', buyInAmount: 10,
      pointsPerBuyIn: 200, participants,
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
        totals: participants.map(person => ({
          participantId: person.id, hasRecordedReturn: true, points: 200,
          buyInUnits: '1', isApproximate: false,
        })),
      } })
      if (path.endsWith('/buy-ins')) return route.fulfill({ json: {
        version: game.rowVersion, canRecord: false, canConfigure: false, capHalves: 8,
        totals: participants.map(person => ({ participantId: person.id, halves: 2, points: 200, amount: '10.00' })),
      } })
      if (path.endsWith('/expenses')) return route.fulfill({ json: {
        version: game.rowVersion, canManage: false, defaultContributorParticipantIds: [], expenses: [],
      } })
      if (path.endsWith('/adjustments/auto-preview')) return route.fulfill({ json: {
        version: 1, discrepancy: -20, previewToken: 'synthetic-proof',
        lines: [
          { participantId: 'player-1', currentPoints: 80, signedPoints: -20, projectedPoints: 60 },
          { participantId: 'player-2', currentPoints: -60, signedPoints: 0, projectedPoints: -60 },
        ],
      } })
      if (request.method() === 'POST' && (path.endsWith('/adjustments') || path.endsWith('/adjustments/auto-confirm'))) {
        attempts.push({ key: request.headers()['idempotency-key'], body: request.postData()! })
        if (attempts.length === 1) {
          game.rowVersion = 2
          return route.abort()
        }
        return route.fulfill({ status: 409, contentType: 'application/problem+json',
          body: JSON.stringify({ type: 'urn:poker-ai:adjustment:stale-uncommitted' }) })
      }
      if (path.endsWith('/adjustments')) return route.fulfill({ json: {
        version: game.rowVersion, canAdjust: true, discrepancy: -20,
        totals: [
          { participantId: 'player-1', hasReturn: true, issuedPoints: 200, returnedPoints: 280,
            originalResult: 80, activeAdjustments: 0, correctedResult: 80 },
          { participantId: 'player-2', hasReturn: true, issuedPoints: 200, returnedPoints: 140,
            originalResult: -60, activeAdjustments: 0, correctedResult: -60 },
        ],
        returns: [], adjustments: [],
      } })
      if (path.endsWith('/reversals')) return route.fulfill({
        json: { version: game.rowVersion, canReverse: false, entries: [], reversals: [] },
      })
      const json = path.endsWith('/groups/') ? [group] : path.endsWith('/games') ? [game] : game
      return route.fulfill({ json })
    })

    await page.goto('/games/immediate')
    await selectAdjustments(page)
    if (kind === 'manual') {
      await page.getByRole('textbox', { name: 'Whole points' }).fill('5')
      await page.getByRole('textbox', { name: 'Reason', exact: true }).fill('Synthetic review')
      await page.getByRole('combobox', { name: 'Adjustment relationship', exact: true }).click()
      await page.getByRole('option', { name: 'Independent of a return' }).click()
      await page.getByRole('button', { name: 'Record adjustment' }).click()
    } else {
      await page.getByRole('button', { name: 'Preview Auto Adjust' }).click()
      await page.getByRole('textbox', { name: 'Auto Adjust reason' }).fill('Synthetic review')
      await page.getByRole('combobox', { name: 'Adjustment relationship for Alex' }).click()
      await page.getByRole('option', { name: 'Independent of a return' }).click()
      await page.getByRole('button', { name: 'Confirm Auto Adjust' }).click()
    }
    await expect(page.getByText(/may have been recorded/)).toBeVisible()
    await page.reload()
    await selectAdjustments(page)
    await page.getByRole('button', { name: 'Retry saved adjustment' }).click()
    await expect(page.getByText(/saved adjustment was not recorded/)).toBeVisible()
    expect(attempts).toHaveLength(2)
    expect(attempts[1]).toEqual(attempts[0])
    await expect(page.getByRole('button', { name: 'Preview Auto Adjust' })).toBeEnabled()
    await page.reload()
    await selectAdjustments(page)
    await expect(page.getByRole('button', { name: 'Retry saved adjustment' })).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Preview Auto Adjust' })).toBeEnabled()
  })
}
