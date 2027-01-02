import { act, render, screen, waitFor, within } from '@testing-library/react'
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

beforeEach(() => {
  vi.clearAllMocks()
  localStorage.clear()
  Object.defineProperty(navigator, 'locks', {
    configurable: true, value: { request: async (_name: string, _options: LockOptions, action: () => Promise<unknown>) => action() },
  })
})

describe('reversal panel', () => {
  it('hides unavailable history on 404, reports server errors and recovers read-only history', async () => {
    const availability = vi.fn()
    const props = { session, onGame: vi.fn(), onAvailabilityChange: availability }
    const ledger = { canReverse: false, entries: [], reversals: [{
      originalEntryType: 'Expense', originalEntryId: 'a', reversalEntryId: 'b', reason: 'Correction',
      actorAccountId: 'synthetic-actor',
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
          minorUnitAmount: 2000, recordedAt: '2026-01-01T12:00:00Z', canReverse: true,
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
          canReverse: true,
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

  it('does not send a cross-tab retry while the original request is in flight', async () => {
    let tail: Promise<unknown> = Promise.resolve()
    Object.defineProperty(navigator, 'locks', {
      configurable: true, value: { request: (_name: string, _options: LockOptions, action: () => Promise<unknown>) => {
        const result = tail.then(action)
        tail = result.catch(() => {})
        return result
      } },
    })
    vi.stubGlobal('crypto', { randomUUID: () => 'cross-tab-key' })
    let finishRequest!: (response: Response) => void
    const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      if (String(input).endsWith('/reversals') && init?.method === 'POST')
        return new Promise<Response>(resolve => { finishRequest = resolve })
      if (String(input).endsWith('/reversals')) return jsonResponse({
        version: 2, canReverse: true, reversals: [], entries: [{
          entryId: 'entry-1', participantId: 'person-1', entryType: 'Adjustment',
          pointQuantity: -5, minorUnitAmount: 0, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true,
        }],
      })
      throw new Error(`Unexpected request: ${String(input)}`)
    })
    vi.stubGlobal('fetch', fetchMock)
    const first = render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)
    const second = render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)
    const user = userEvent.setup()
    await user.click(await within(first.container).findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(within(first.container).getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /Adjustment/ }))
    await user.type(within(first.container).getByRole('textbox', { name: 'Reason' }), 'Correction')
    await user.click(within(first.container).getByRole('button', { name: 'Reverse entry' }))
    await waitFor(() => expect(finishRequest).toBeTypeOf('function'))
    const scope = localStorage.key(0)!
    window.dispatchEvent(new StorageEvent('storage', { key: scope, newValue: localStorage.getItem(scope) }))
    await user.click(await within(second.container).findByRole('button', { name: 'Retry same reversal' }))
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(1)
    finishRequest(jsonResponse({}, 403))
    expect(await within(second.container).findByText(/resolved in another tab/)).toBeVisible()
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(1)
    expect(localStorage.getItem(scope)).toBeNull()
  })

  it.each(['unmount', 'account switch'] as const)(
    'does not send a queued retry after %s and preserves the original account request',
    async change => {
      let actor = 'synthetic'
      const mutableSession: AuthSession = {
        ...session, get accountKey() { return actor },
        getAccessToken: vi.fn(async () => `token-${actor}`),
      }
      const scope = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
      const saved = JSON.stringify({
        key: 'saved-key', entryType: 'Adjustment',
        body: { participantId: 'person-1', originalEntryId: 'entry-1', expectedVersion: 2, reason: 'Saved' },
      })
      localStorage.setItem(scope, saved)
      let release!: () => void
      let signal!: AbortSignal
      Object.defineProperty(navigator, 'locks', {
        configurable: true, value: { request: (_name: string, options: LockOptions, action: () => Promise<unknown>) =>
          new Promise((resolve, reject) => {
            signal = options.signal!
            signal.addEventListener('abort', () => reject(new DOMException('Aborted', 'AbortError')))
            release = () => { if (!signal.aborted) void action().then(resolve, reject) }
          }) },
      })
      const fetchMock = vi.fn(async (_input: RequestInfo | URL, init?: RequestInit) => {
        if (init?.method === 'POST') throw new Error('Unexpected reversal')
        return jsonResponse({ version: 2, canReverse: true, entries: [], reversals: [] })
      })
      vi.stubGlobal('fetch', fetchMock)
      const view = render(<ThemeProvider theme={theme}>
        <ReversalsPanel game={game} session={mutableSession} onGame={vi.fn()} />
      </ThemeProvider>)
      const user = userEvent.setup()
      await user.click(await screen.findByRole('button', { name: 'Retry same reversal' }))
      await waitFor(() => expect(release).toBeTypeOf('function'))
      if (change === 'unmount') view.unmount()
      actor = 'different-account'
      await act(async () => { release() })
      if (change === 'unmount') expect(signal.aborted).toBe(true)
      else expect(await screen.findByText(/Sign in again before recording a reversal/)).toBeVisible()
      expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)
      expect(localStorage.getItem(scope)).toBe(saved)
    },
  )

  it('rechecks the initiating account after token acquisition and preserves an uncertain retry', async () => {
    let actor = 'synthetic'
    let releaseToken!: (token: string) => void
    let calls = 0
    const mutableSession: AuthSession = {
      ...session, get accountKey() { return actor },
      getAccessToken: vi.fn(() => ++calls === 1
        ? Promise.resolve('token-synthetic')
        : new Promise<string>(resolve => { releaseToken = resolve })),
    }
    const scope = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
    const saved = JSON.stringify({
      key: 'saved-key', entryType: 'Adjustment',
      body: { participantId: 'person-1', originalEntryId: 'entry-1', expectedVersion: 2, reason: 'Saved' },
    })
    localStorage.setItem(scope, saved)
    const fetchMock = vi.fn(async (_input: RequestInfo | URL, init?: RequestInit) => {
      if (init?.method === 'POST') throw new Error('Unexpected reversal')
      return jsonResponse({ version: 2, canReverse: true, entries: [], reversals: [] })
    })
    vi.stubGlobal('fetch', fetchMock)
    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={mutableSession} onGame={vi.fn()} />
    </ThemeProvider>)
    const user = userEvent.setup()
    await screen.findByRole('combobox', { name: 'Participant' })
    await user.click(screen.getByRole('button', { name: 'Retry same reversal' }))
    await waitFor(() => expect(releaseToken).toBeTypeOf('function'))
    actor = 'different-account'
    await act(async () => releaseToken('token-different-account'))
    expect(await screen.findByText(/Sign in again before recording a reversal/)).toBeVisible()
    expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)
    expect(localStorage.getItem(scope)).toBe(saved)
  })

  it('notifies the game context of a committed reversal even after the panel unmounts', async () => {
    const scope = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
    localStorage.setItem(scope, JSON.stringify({
      key: 'saved-key', entryType: 'Adjustment',
      body: { participantId: 'person-1', originalEntryId: 'entry-1', expectedVersion: 2, reason: 'Saved' },
    }))
    let finishPost!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn(async (_input: RequestInfo | URL, init?: RequestInit) =>
      init?.method === 'POST'
        ? new Promise<Response>(resolve => { finishPost = resolve })
        : jsonResponse({ version: 2, canReverse: true, entries: [], reversals: [] })))
    const onReversed = vi.fn()
    const view = render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} onReversed={onReversed} />
    </ThemeProvider>)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Retry same reversal' }))
    await waitFor(() => expect(finishPost).toBeTypeOf('function'))
    view.unmount()
    await act(async () => finishPost(jsonResponse({ version: 3 })))
    expect(onReversed).toHaveBeenCalledWith(3)
    expect(localStorage.getItem(scope)).toBeNull()
  })

  it('preserves a pending request and does not announce an invalid receipt version', async () => {
    const scope = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
    const saved = JSON.stringify({
      key: 'saved-key', entryType: 'Adjustment',
      body: { participantId: 'person-1', originalEntryId: 'entry-1', expectedVersion: 2, reason: 'Saved' },
    })
    localStorage.setItem(scope, saved)
    vi.stubGlobal('fetch', vi.fn(async (_input: RequestInfo | URL, init?: RequestInit) =>
      init?.method === 'POST'
        ? jsonResponse({ version: 4 })
        : jsonResponse({ version: 2, canReverse: true, entries: [], reversals: [] })))
    const onReversed = vi.fn()
    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} onReversed={onReversed} />
    </ThemeProvider>)
    await userEvent.setup().click(await screen.findByRole('button', { name: 'Retry same reversal' }))
    expect(await screen.findByText(/Invalid reversal receipt/)).toBeVisible()
    expect(onReversed).not.toHaveBeenCalled()
    expect(localStorage.getItem(scope)).toBe(saved)
  })

  it('clears an unsent reason when the entry, participant or reviewed version changes', async () => {
    const other = { id: 'person-2', profileId: 'profile-2', displayName: 'Blair', joinOrder: 2, isHost: false }
    const currentGame = { ...game, participants: [...game.participants, other] }
    let version = 2
    const posts: Array<{ participantId: string; reason: string }> = []
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      if (init?.method === 'POST') {
        posts.push(JSON.parse(String(init.body)))
        return jsonResponse({ version: 4 })
      }
      if (String(input).endsWith('/games/game-1')) return jsonResponse({ ...currentGame, rowVersion: 4 })
      return jsonResponse({
      version, canReverse: true, reversals: [],
      entries: [
        { entryId: 'a', participantId: 'person-1', entryType: 'Adjustment', pointQuantity: -5,
          minorUnitAmount: 0, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z', canReverse: true },
        { entryId: 'b', participantId: 'person-1', entryType: 'Adjustment', pointQuantity: -7,
          minorUnitAmount: 0, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z', canReverse: true },
        { entryId: 'c', participantId: 'person-2', entryType: 'Adjustment', pointQuantity: -9,
          minorUnitAmount: 0, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z', canReverse: true },
      ],
      })
    }))
    const panel = (rowVersion: number) => <ThemeProvider theme={theme}>
      <ReversalsPanel game={{ ...currentGame, rowVersion }} session={session} onGame={vi.fn()} />
    </ThemeProvider>
    const view = render(panel(2))
    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /-5 points/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Correct Alex')
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /-7 points/ }))
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Another Alex correction')
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Blair' }))
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /-9 points/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Correct Blair')
    version = 3
    view.rerender(panel(3))
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Reverse entry' })).toBeDisabled()
    await user.click(await screen.findByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /-9 points/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Reviewed Blair correction')
    await user.click(screen.getByRole('button', { name: 'Reverse entry' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(posts[0]).toMatchObject({ participantId: 'person-2', reason: 'Reviewed Blair correction' })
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
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true,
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
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true,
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

  it('only offers entries the current organizer can reverse and shows the reversal actor', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => jsonResponse({
      version: 2, canReverse: true,
      entries: [
        { entryId: 'buy-in', participantId: 'person-1', entryType: 'BuyIn', pointQuantity: 200,
          minorUnitAmount: 1000, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z', canReverse: false },
        { entryId: 'adjustment', participantId: 'person-1', entryType: 'Adjustment', pointQuantity: -5,
          minorUnitAmount: 0, hasHalfMinorUnit: false, recordedAt: '2026-01-01T12:00:00Z', canReverse: true },
      ],
      reversals: [{ originalEntryType: 'Adjustment', originalEntryId: 'old',
        reversalEntryId: 'marker', reason: 'Synthetic recount', actorAccountId: 'synthetic-organizer' }],
    })))
    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)

    expect(await screen.findByText(/synthetic-organizer/)).toBeVisible()
    const user = userEvent.setup()
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    expect(screen.getByRole('option', { name: /Adjustment.*-5 points/ })).toBeVisible()
    expect(screen.queryByRole('option', { name: /BuyIn/ })).not.toBeInTheDocument()
  })

  it('retains an uncertain reversal across rejected retries and remount until exact replay succeeds', async () => {
    const posts: Array<{ key: string | null; body: string | undefined }> = []
    let responseStatus = 503
    const savedKey = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-reversal-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/reversals') && init?.method === 'POST') {
        posts.push({ key: new Headers(init.headers).get('Idempotency-Key'), body: init.body as string | undefined })
        return responseStatus === 200
          ? jsonResponse({ originalEntryId: 'entry-1', reversalEntryIds: ['marker'], reason: 'Synthetic', version: 3 })
          : jsonResponse({}, responseStatus)
      }
      if (url.endsWith('/reversals')) return jsonResponse({
        version: 2, canReverse: true, reversals: [],
        entries: [{ entryId: 'entry-1', participantId: 'person-1', entryType: 'Adjustment',
          pointQuantity: -5, minorUnitAmount: 0, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true }],
      })
      if (url.endsWith('/games/game-1')) return jsonResponse({ ...game, rowVersion: 3 })
      throw new Error(`Unexpected request: ${url}`)
    }))
    const panel = <ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>
    const view = render(panel)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
    await user.click(screen.getByRole('option', { name: /Adjustment/ }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Synthetic')
    await user.click(screen.getByRole('button', { name: 'Reverse entry' }))
    expect(await screen.findByText(/may have been saved/)).toBeVisible()
    const saved = localStorage.getItem(savedKey)
    expect(saved).not.toBeNull()
    expect(screen.getByRole('button', { name: 'Reverse entry' })).toBeDisabled()

    responseStatus = 403
    await user.click(screen.getByRole('button', { name: 'Retry same reversal' }))
    expect(await screen.findByText('Reversal access unavailable.')).toBeVisible()
    expect(localStorage.getItem(savedKey)).toBe(saved)
    responseStatus = 409
    await user.click(screen.getByRole('button', { name: 'Retry same reversal' }))
    expect(await screen.findByText(/Game refreshed. Review the current entry/)).toBeVisible()
    expect(localStorage.getItem(savedKey)).toBe(saved)
    view.unmount()

    responseStatus = 200
    render(panel)
    await user.click(await screen.findByRole('button', { name: 'Retry same reversal' }))
    expect(await screen.findByText(/draft settlement previews were invalidated/)).toBeVisible()
    expect(posts).toHaveLength(4)
    expect(posts[1]).toEqual(posts[0])
    expect(posts[2]).toEqual(posts[0])
    expect(posts[3]).toEqual(posts[0])
    expect(localStorage.getItem(savedKey)).toBeNull()
  })

  it('clears only a definitively uncommitted retry and blocks new work when game refresh fails', async () => {
    const savedKey = 'poker.pending-reversal:' + JSON.stringify(['synthetic', 'group-1', 'game-1'])
    localStorage.setItem(savedKey, JSON.stringify({
      key: 'synthetic-reversal-key', entryType: 'Adjustment',
      body: { participantId: 'person-1', originalEntryId: 'entry-1', expectedVersion: 2, reason: 'Synthetic' },
    }))
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/reversals') && init?.method === 'POST')
        return jsonResponse({ type: 'urn:poker-ai:reversal:stale-uncommitted' }, 409)
      if (url.endsWith('/reversals')) return jsonResponse({
        version: 2, canReverse: true, reversals: [],
        entries: [{ entryId: 'entry-1', participantId: 'person-1', entryType: 'Adjustment',
          pointQuantity: -5, minorUnitAmount: 0, hasHalfMinorUnit: false,
          recordedAt: '2026-01-01T12:00:00Z', canReverse: true }],
      })
      if (url.endsWith('/games/game-1')) return jsonResponse({}, 503)
      throw new Error(`Unexpected request: ${url}`)
    }))
    render(<ThemeProvider theme={theme}>
      <ReversalsPanel game={game} session={session} onGame={vi.fn()} />
    </ThemeProvider>)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Retry same reversal' }))
    expect(await screen.findByText(/game refresh failed/)).toBeVisible()
    expect(localStorage.getItem(savedKey)).toBeNull()
    expect(screen.getByRole('button', { name: 'Reverse entry' })).toBeDisabled()
  })
})
