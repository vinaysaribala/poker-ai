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

test('organizer can recover a purchase across game changes and tab closure only while authorized', async ({ page, context }) => {
  let actor = 'synthetic-organizer'
  let readOnly = false
  await context.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export function readAuthConfig() {
      return { valid: true, config: { apiScope: 'synthetic-scope' } };
    }`,
  }))
  await context.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: '${actor}',
        getAccessToken: async () => 'synthetic-token',
        subscribe: (listener) => { listener(); return () => {}; } };
    }`,
  }))

  await context.route('**/src/realtime/realtimeClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export async function connectRealtime() { return {setGame: async()=>{}, stop: async()=>{}} }',
  }))
  const group = { id: 'group', name: 'Synthetic table' }
  const person = { id: 'player', profileId: 'profile', displayName: 'Alex', joinOrder: 1, isHost: true }
  const game = {
    id: 'game', groupId: group.id, state: 'Active', rowVersion: 1, currencyCode: 'USD',
    timeZoneId: 'UTC', startedAt: '2026-01-01T00:00:00Z', buyInAmount: 10.01,
    pointsPerBuyIn: 200, participants: [person],
  }
  const attempts: Array<{ key: string; body: string }> = []
  let deniedProfiles = false
  await context.route('**/api/v1/groups/**', async route => {
    const request = route.request()
    const path = new URL(request.url()).pathname
    if (path.endsWith('/access')) return route.fulfill({ json: readOnly
      ? { role: 'Player', allowedOperations: [] }
      : { role: 'Organizer', allowedOperations: ['RecordBuyInsAndReturns'] } })
    if (path.endsWith('/reversals') && request.method() === 'GET') {
      return route.fulfill({ json: { version: game.rowVersion, canReverse: false, entries: [], reversals: [] } })
    }
    if (path.endsWith('/adjustments') && request.method() === 'GET') {
      return route.fulfill({ json: {
        version: game.rowVersion, canAdjust: false, discrepancy: null, totals: [], returns: [], adjustments: [],
      } })
    }
    if (path.endsWith('/profiles')) {
      deniedProfiles = true
      return route.fulfill({ status: 403 })
    }
    if (path.endsWith('/returns')) {
      return route.fulfill({ json: {
        version: game.rowVersion,
        canRecord: !readOnly,
        totals: game.participants.map(participant => ({
          participantId: participant.id,
          hasRecordedReturn: false,
          points: 0,
          buyInUnits: '0',
          isApproximate: false,
        })),
      } })
    }
    if (path.endsWith('/buy-ins')) {
      if (request.method() === 'POST') {
        attempts.push({ key: request.headers()['idempotency-key'], body: request.postData()! })
        game.rowVersion = 2
        if (attempts.length === 1) return route.abort()
        if (attempts.length === 2) return route.fulfill({ status: 403 })
        return route.fulfill({ json: { participantId: person.id, amount: '5.005', currency: 'USD', points: 100, version: 2 } })
      }
      return route.fulfill({ json: {
        version: game.rowVersion, canRecord: !readOnly, canConfigure: false, capHalves: 1,
        totals: [{ participantId: person.id, halves: attempts.length ? 1 : 0,
          points: attempts.length ? 100 : 0, amount: attempts.length ? '5.005' : '0.00' }],
      } })
    }
    const json = path.endsWith('/groups/') ? [group] : path.endsWith('/games')
      ? [game, { ...game, id: 'other', currencyCode: 'INR' }] : game
    await route.fulfill({ json })
  })
  await page.goto('/games/immediate')
  await selectSection(page, 'Buy-ins')
  const input = page.getByRole('textbox', { name: 'Buy-ins for Alex' })
  await expect(input).toHaveValue('1')
  await input.fill('0.25')
  await page.getByRole('button', { name: 'Record buy-in' }).click()
  await expect(page.getByText(/in half increments/)).toBeVisible()
  expect(attempts).toHaveLength(0)
  await page.getByRole('button', { name: '+0.5', exact: true }).click()
  const retry = page.getByRole('button', { name: 'Retry same purchase' })
  await expect(retry).toBeVisible()
  expect(deniedProfiles).toBe(true)
  const picker = page.getByRole('combobox', { name: 'Game', exact: true })
  await picker.click()
  await page.getByRole('option', { name: /INR/ }).click()
  await expect(retry).toHaveCount(0)
  await picker.click()
  await page.getByRole('option', { name: /USD/ }).click()
  await selectSection(page, 'Buy-ins')
  await expect(retry).toBeVisible()
  readOnly = true
  await page.reload()
  await expect(page.getByText('Read-only game access')).toBeVisible()
  await expect(page.getByRole('button', { name: 'End game' })).toHaveCount(0)
  await selectSection(page, 'Buy-ins')
  await expect(page.getByText(/0.5 buy-ins · 100 points · USD 5.005/)).toBeVisible()
  await expect(retry).toHaveCount(0)
  await expect(input).toHaveCount(0)
  readOnly = false
  actor = 'another-organizer'
  await page.reload()
  await selectSection(page, 'Buy-ins')
  await expect(page.getByText('Player limit reached')).toBeVisible()
  await expect(retry).toHaveCount(0)
  await page.close()
  actor = 'synthetic-organizer'
  const reopened = await context.newPage()
  await reopened.goto('/games/immediate')
  await selectSection(reopened, 'Buy-ins')
  const recovered = reopened.getByRole('button', { name: 'Retry same purchase' })
  await expect(recovered).toBeVisible()
  expect(attempts).toHaveLength(1)
  await recovered.click()
  await expect(reopened.getByText(/Buy-in access unavailable/)).toBeVisible()
  await reopened.reload()
  await selectSection(reopened, 'Buy-ins')
  await recovered.click()
  await expect(reopened.getByText('Recorded 100 points · USD 5.005')).toBeVisible()
  expect(attempts).toHaveLength(3)
  expect(attempts[2]).toEqual(attempts[0])
  expect(attempts[0].key).toBeTruthy()
  expect(attempts[1]).toEqual(attempts[0])
  expect(JSON.parse(attempts[0].body)).toEqual({ participantId: person.id, halves: 1, expectedVersion: 1 })
  await reopened.reload()
  await selectSection(reopened, 'Buy-ins')
  await expect(reopened.getByText('Player limit reached')).toBeVisible()
  await expect(recovered).toHaveCount(0)
  await expect(reopened.getByText(/0.5 buy-ins · 100 points · USD 5.005/)).toBeVisible()
})
