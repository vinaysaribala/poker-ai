import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { theme } from '../theme'
import { ReversalsPanel } from './ReversalsPanel'
import { ExpensesPanel } from './ExpensesPanel'
import { useState } from 'react'

type Game = components['schemas']['GameView']

const game: Game = {
  id: 'game-1', groupId: 'group-1', currencyCode: 'USD', timeZoneId: 'UTC',
  buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
  startedAt: '2026-01-01T12:00:00Z', endedAt: null, rowVersion: 2,
  participants: [
    { id: 'person-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: true },
  ],
}

const session: AuthSession = {
  signedIn: true, syncing: false, receivedRedirect: false, accountKey: 'synthetic',
  signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic'),
  subscribe: vi.fn(() => () => {}),
}

function jsonResponse(data: unknown, status = 200) {
  return new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
}

beforeEach(() => vi.clearAllMocks())

describe('reversal panel', () => {
  it('hides unavailable history on 404, reports server errors and recovers read-only history', async () => {
    const availability = vi.fn()
    const props = { session, onGame: vi.fn(), onAvailabilityChange: availability }
    const ledger = { canReverse: false, entries: [], reversals: [{
      originalEntryType: 'Expense', originalEntryId: 'a', reversalEntryId: 'b', reason: 'Correction',
    }] }
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(jsonResponse(ledger))
      .mockResolvedValueOnce(jsonResponse({}, 404))
      .mockResolvedValueOnce(jsonResponse({}, 503))
      .mockResolvedValueOnce(jsonResponse(ledger)))
    const panel = (rowVersion: number) => <ReversalsPanel {...props} game={{ ...game, rowVersion }} />
    const view = render(panel(2))
    expect(await screen.findByText(/Correction/)).toBeVisible()
    view.rerender(panel(3))
    await waitFor(() => expect(availability).toHaveBeenLastCalledWith(false))
    expect(screen.queryByText(/Correction/)).not.toBeInTheDocument()
    expect(screen.queryByText(/could not be loaded/)).not.toBeInTheDocument()
    view.rerender(panel(4))
    expect(await screen.findByText(/could not be loaded/)).toBeVisible()
    expect(availability).toHaveBeenLastCalledWith(true)
    view.rerender(panel(5))
    expect(await screen.findByText(/Correction/)).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Reverse entry' })).not.toBeInTheDocument()
  })

  it('reloads expenses immediately even when the game refresh fails', async () => {
    let reversed = false
    const readExpenses = vi.fn(() => jsonResponse({
      version: reversed ? 3 : 2, canManage: false,
      defaultContributorParticipantIds: [],
      expenses: reversed ? [{
        entryId: 'other', description: 'Snacks', payerParticipantId: 'person-1',
        contributorParticipantIds: ['person-1'], currencyCode: 'USD', amount: '5.00',
        usesGameDefaults: false,
        allocations: [{ participantId: 'person-1', minorUnits: 500, amount: '5.00' }],
      }] : [{
        entryId: 'food', description: 'Dinner', payerParticipantId: 'person-1',
        contributorParticipantIds: ['person-1'], currencyCode: 'USD', amount: '20.00',
        usesGameDefaults: false,
        allocations: [{ participantId: 'person-1', minorUnits: 2000, amount: '20.00' }],
      }],
    }))
    vi.stubGlobal('crypto', { randomUUID: () => 'expense-reversal-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/expenses')) return readExpenses()
      if (url.endsWith('/reversals') && init?.method === 'POST') {
        reversed = true
        return jsonResponse({ version: 3 })
      }
      if (url.endsWith('/reversals')) return jsonResponse({
        version: reversed ? 3 : 2, canReverse: true, reversals: [],
        entries: reversed ? [] : [{
          entryId: 'food', participantId: 'person-1', entryType: 'Expense',
          minorUnitAmount: 2000, recordedAt: '2026-01-01T12:00:00Z',
        }],
      })
      return jsonResponse({}, 503)
    }))
    function Panels() {
      const [version, setVersion] = useState(0)
      return <>
        <ExpensesPanel game={game} session={session} onGame={vi.fn()}
          onAvailabilityChange={vi.fn()} reversalVersion={version} />
        <ReversalsPanel game={game} session={session} onGame={vi.fn()} onExpenseReversed={setVersion} />
      </>
    }
    render(<ThemeProvider theme={theme}><Panels /></ThemeProvider>)
    const user = userEvent.setup()
    expect(await screen.findByText('Dinner')).toBeVisible()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /Expense/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Duplicate')
    await user.click(screen.getByRole('button', { name: 'Reverse entry' }))
    await waitFor(() => expect(readExpenses).toHaveBeenCalledTimes(2))
    expect(await screen.findByText('Snacks')).toBeVisible()
    expect(screen.queryByText('Dinner')).not.toBeInTheDocument()
  })

  it('selects a timestamped original and reports draft invalidation', async () => {
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-reversal-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/reversals') && init?.method === 'POST') {
        return jsonResponse({ originalEntryId: 'entry-1', reversalEntryIds: ['reversal-1'], reason: 'Wrong purchase', version: 3 })
      }
      if (url.endsWith('/reversals')) return jsonResponse({
        version: 2,
        canReverse: true,
        entries: [{
          entryId: 'entry-1', participantId: 'person-1', entryType: 'BuyIn',
          pointQuantity: 200, minorUnitAmount: 1000, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z',
        }],
        reversals: [],
      })
      if (url.endsWith('/games/game-1')) return jsonResponse({ ...game, rowVersion: 4 })
      if (url.endsWith('/games/game-1')) return jsonResponse({ ...game, rowVersion: 3 })
      throw new Error(`Unexpected request: ${url}`)
    }))

    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)

    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(await screen.findByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /BuyIn.*200 points/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Wrong purchase')
    await user.click(screen.getByRole('button', { name: 'Reverse entry' }))

    expect(await screen.findByText(/draft settlement previews were invalidated/)).toBeVisible()
  })

  it('formats a half-cent purchase without mislabeling it as whole cents', async () => {
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-reversal-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url.endsWith('/reversals')) return jsonResponse({
        version: 2,
        canReverse: true,
        entries: [{
          entryId: 'entry-1', participantId: 'person-1', entryType: 'BuyIn',
          pointQuantity: 200, minorUnitAmount: 500, hasHalfMinorUnit: true,
          recordedAt: '2026-01-01T12:00:00Z',
        }],
        reversals: [],
      })
      throw new Error(`Unexpected request: ${url}`)
    }))

    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)

    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(await screen.findByRole('combobox', { name: 'Original entry' }))
    expect(await screen.findByRole('option', { name: /5\.005 USD.*200 points/ })).toBeVisible()
  })

  it('refreshes without uncertainty retry after a stale 409', async () => {
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-reversal-key' })
    const onGame = vi.fn()
    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/reversals') && init?.method === 'POST') return jsonResponse({}, 409)
      if (url.endsWith('/reversals')) return jsonResponse({
        version: 3, canReverse: true,
        entries: [{
          entryId: 'entry-1', participantId: 'person-1', entryType: 'BuyIn',
          pointQuantity: 200, minorUnitAmount: 1000, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z',
        }],
        reversals: [],
      })
      if (url.endsWith('/games/game-1')) return jsonResponse({ ...game, rowVersion: 4 })
      throw new Error(`Unexpected request: ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)

    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={{ ...game, rowVersion: 3 }} session={session} onGame={onGame} />
    </ThemeProvider>)

    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(await screen.findByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /10\.00 USD.*200 points/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Wrong purchase')
    await user.click(screen.getByRole('button', { name: 'Reverse entry' }))

    expect(await screen.findByText(/Game refreshed. Review the current entry/)).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Retry same reversal' })).not.toBeInTheDocument()
    await waitFor(() => expect(onGame).toHaveBeenCalledWith(expect.objectContaining({ rowVersion: 4 })))
    expect(fetchMock.mock.calls.some(call => String(call[0]).endsWith('/games/game-1'))).toBe(true)
  })
})
