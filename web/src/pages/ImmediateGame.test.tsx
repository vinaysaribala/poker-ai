import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthSession } from '../auth/authClient'
import { getAuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { connectRealtime } from '../realtime/realtimeClient'
import { theme } from '../theme'
import { ImmediateGame } from './ImmediateGame'

vi.mock('../auth/authClient', () => ({ getAuthSession: vi.fn() }))
vi.mock('../auth/authConfig', () => ({ readAuthConfig: vi.fn() }))
vi.mock('../realtime/realtimeClient', () => ({ connectRealtime: vi.fn() }))

const groups = [
  { id: 'group-a', name: 'Alpha', settingsVersion: 1 },
  { id: 'group-b', name: 'Beta', settingsVersion: 1 },
]
const organizer = { role: 'Organizer', allowedOperations: ['CreateGames', 'AddPlayersToGames', 'FinalizeSettlements'] }
const game = {
  id: 'game-1', groupId: 'group-a', currencyCode: 'USD', timeZoneId: 'UTC',
  buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
  startedAt: '2026-01-01T12:00:00Z', endedAt: null, rowVersion: 1, participants: [],
}

function deferred<T>() {
  let resolve!: (value: T) => void
  const promise = new Promise<T>(done => { resolve = done })
  return { promise, resolve }
}

function jsonResponse(data: unknown) {
  return new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })
}

let listener: (error?: Error) => void
let session: AuthSession
let callbacks: Map<string, { refresh: () => Promise<void>; revoked: () => void | Promise<void> }>

beforeEach(() => {
  vi.clearAllMocks()
  callbacks = new Map()
  session = {
    signedIn: true, syncing: false, receivedRedirect: false,
    signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic'),
    subscribe: callback => { listener = callback; callback(); return () => {} },
  }
  vi.mocked(getAuthSession).mockResolvedValue(session)
  vi.mocked(readAuthConfig).mockReturnValue({
    valid: true,
    config: {
      clientId: 'synthetic', tenantId: 'synthetic', authority: 'https://example.invalid',
      redirectUri: 'http://localhost:5173/auth/callback', apiScope: 'synthetic',
    },
  })
  vi.mocked(connectRealtime).mockImplementation(async (_session, groupId, _getGame, refresh, revoked) => {
    callbacks.set(groupId, { refresh, revoked })
    return { setGame: vi.fn().mockResolvedValue(undefined), stop: vi.fn().mockResolvedValue(undefined) }
  })
})

function renderPage() {
  return render(<ThemeProvider theme={theme}><ImmediateGame groupName="Synthetic" /></ThemeProvider>)
}

describe('immediate game realtime races', () => {
  it.each(['delayed', 'failed'] as const)(
    'invalidates adjustment previews immediately when reversal game refresh is %s',
    async refresh => {
      localStorage.clear()
      session = { ...session, accountKey: 'synthetic-organizer' }
      vi.mocked(getAuthSession).mockResolvedValue(session)
      Object.defineProperty(navigator, 'locks', {
        configurable: true, value: {
          request: async (_name: string, _options: LockOptions, action: () => Promise<unknown>) => action(),
        },
      })
      const first = { id: 'player-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: true }
      const second = { id: 'player-2', profileId: 'profile-2', displayName: 'Blair', joinOrder: 2, isHost: false }
      const initialGame = { ...game, participants: [first, second] }
      const adjustmentLedger = {
        version: 1, canAdjust: true, discrepancy: -20, returns: [], adjustments: [],
        totals: [
          { participantId: first.id, hasReturn: true, originalResult: 80, activeAdjustments: 0, correctedResult: 80 },
          { participantId: second.id, hasReturn: true, originalResult: -60, activeAdjustments: 0, correctedResult: -60 },
        ],
      }
      const gameRefresh = deferred<Response>()
      const ledgerRefresh = deferred<Response>()
      let reversed = false
      const writes: string[] = []
      vi.stubGlobal('fetch', vi.fn(async (path: string, init?: RequestInit) => {
        if (path.endsWith('/groups/')) return jsonResponse(groups)
        if (path.endsWith('/games')) return jsonResponse([initialGame])
        if (path.endsWith('/profiles')) return jsonResponse([])
        if (path.endsWith('/access')) return jsonResponse(organizer)
        if (path.endsWith('/adjustments/auto-preview')) return jsonResponse({
          version: 1, discrepancy: -20, previewToken: 'synthetic-proof',
          lines: [{ participantId: first.id, currentPoints: 80, signedPoints: -20, projectedPoints: 60 }],
        })
        if (path.endsWith('/adjustments/auto-confirm')) {
          writes.push('auto-confirm')
          return jsonResponse({})
        }
        if (path.endsWith('/adjustments'))
          return reversed ? ledgerRefresh.promise.then(result => result.clone()) : jsonResponse(adjustmentLedger)
        if (path.endsWith('/reversals') && init?.method === 'POST') {
          writes.push('reversal')
          reversed = true
          return jsonResponse({ version: 2 })
        }
        if (path.endsWith('/reversals')) return jsonResponse({
          version: reversed ? 2 : 1, canReverse: true, reversals: [],
          entries: reversed ? [] : [{
            entryId: 'adjustment-1', participantId: first.id, entryType: 'Adjustment',
            pointQuantity: -5, minorUnitAmount: 0, hasHalfMinorUnit: false,
            recordedAt: '2026-01-01T12:00:00Z', canReverse: true,
          }],
        })
        if (path.endsWith('/games/game-1'))
          return refresh === 'failed' ? new Response(null, { status: 503 }) : gameRefresh.promise
        if (path.endsWith('/expenses')) return jsonResponse({
          version: 1, canManage: false, defaultContributorParticipantIds: [], expenses: [],
        })
        if (path.endsWith('/buy-ins')) return jsonResponse({
          version: 1, canRecord: false, canConfigure: false, capHalves: 8, totals: [],
        })
        if (path.endsWith('/returns')) return jsonResponse({ version: 1, canRecord: false, totals: [] })
        throw new Error(`Unexpected request: ${path}`)
      }))
      const user = userEvent.setup()
      renderPage()
      await screen.findByRole('heading', { name: 'Active · USD 10/200 points' })
      await user.click(screen.getByRole('tab', { name: 'Adjustments' }))
      await user.click(await screen.findByRole('button', { name: 'Preview Auto Adjust' }))
      await user.type(await screen.findByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic')
      await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
      await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
      expect(screen.getByRole('button', { name: 'Confirm Auto Adjust' })).toBeEnabled()
      await user.click(screen.getByRole('tab', { name: 'Reversals' }))
      await user.click(await screen.findByRole('combobox', { name: 'Participant' }))
      await user.click(screen.getByRole('option', { name: 'Alex' }))
      await user.click(screen.getByRole('combobox', { name: 'Original entry' }))
      await user.click(screen.getByRole('option', { name: /Adjustment/ }))
      await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Correction')
      await user.click(screen.getByRole('button', { name: 'Reverse entry' }))
      await waitFor(() => expect(writes).toEqual(['reversal']))
      await user.click(screen.getByRole('tab', { name: 'Adjustments' }))
      expect(await screen.findByText('Adjustment results are refreshing after a reversal.')).toBeVisible()
      expect(screen.queryByRole('button', { name: 'Confirm Auto Adjust' })).not.toBeInTheDocument()
      expect(screen.queryByText(/Alex: original 80/)).not.toBeInTheDocument()
      await act(async () => ledgerRefresh.resolve(jsonResponse({ ...adjustmentLedger, version: 2 })))
      expect(await screen.findByText(/Alex: original 80/)).toBeVisible()
      expect(screen.getByRole('button', { name: 'Preview Auto Adjust' })).toBeDisabled()
      if (refresh === 'delayed') {
        await act(async () => gameRefresh.resolve(jsonResponse({ ...initialGame, rowVersion: 2 })))
        await waitFor(() => expect(screen.getByRole('button', { name: 'Preview Auto Adjust' })).toBeEnabled())
      } else {
        expect(screen.getByText('Adjustment results are refreshing after a reversal.')).toBeVisible()
      }
      expect(writes).toEqual(['reversal'])
    },
  )

  it('switches accessible sections without losing drafts or sending writes', async () => {
    const person = {
      id: 'participant-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: true,
    }
    const currentGame = { ...game, participants: [person] }
    const writeRequests: string[] = []
    const fetchMock = vi.fn(async (path: string, init?: RequestInit) => {
      if (path.endsWith('/access')) return jsonResponse(organizer)
      if (init?.method && init.method !== 'GET') writeRequests.push(init.method)
      if (path.endsWith('/groups/')) return jsonResponse(groups)
      if (path.endsWith('/games')) return jsonResponse([currentGame])
      if (path.endsWith('/profiles')) return jsonResponse([])
      if (path.endsWith('/buy-ins')) return jsonResponse({
        version: 1, canRecord: true, canConfigure: false, capHalves: 8,
        totals: [{ participantId: person.id, halves: 2, points: 200, amount: '10.00' }],
      })
      if (path.endsWith('/returns')) return jsonResponse({
        version: 1, canRecord: true,
        totals: [{
          participantId: person.id, hasRecordedReturn: false, points: 0,
          buyInUnits: '0', isApproximate: false,
        }],
      })
      if (path.endsWith('/expenses')) return jsonResponse({
        version: 1, canManage: false, defaultContributorParticipantIds: [], expenses: [],
      })
      if (path.endsWith('/reversals')) return jsonResponse({
        version: 1, canReverse: false, entries: [], reversals: [],
      })
      if (path.endsWith('/adjustments')) return jsonResponse({
        version: 1, canAdjust: true, discrepancy: null, totals: [], returns: [], adjustments: [],
      })
      return jsonResponse(currentGame)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    const { container } = renderPage()

    await screen.findByRole('heading', { name: 'Active · USD 10/200 points' })
    expect(screen.getByRole('button', { name: 'Clear host for Alex' })).toBeVisible()
    const removeAction = screen.getByRole('button', { name: 'Remove Alex from game' })
    expect(removeAction).toBeVisible()
    await user.hover(removeAction)
    expect(await screen.findByRole('tooltip')).toHaveTextContent('Remove Alex from game')
    await user.unhover(removeAction)
    const playersTab = screen.getByRole('tab', { name: 'Players' })
    await user.click(playersTab)
    await user.keyboard('{ArrowRight}')
    const buyInsTab = screen.getByRole('tab', { name: 'Buy-ins' })
    expect(buyInsTab).toHaveAttribute('aria-selected', 'true')

    const buyInAmount = await screen.findByRole('textbox', { name: 'Buy-ins for Alex' })
    await user.clear(buyInAmount)
    await user.type(buyInAmount, '0.5')
    await user.click(screen.getByRole('tab', { name: 'Returns' }))
    expect(container.querySelector('#game-panel-buy-ins')).toHaveAttribute('hidden')
    expect(screen.queryByRole('textbox', { name: 'Buy-ins for Alex' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('tab', { name: 'Buy-ins' }))
    expect(screen.getByRole('textbox', { name: 'Buy-ins for Alex' })).toHaveValue('0.5')
    expect(writeRequests).toEqual([])
  })

  it('allows full roster reads without Player writes and removes inaccessible games on refresh', async () => {
    const own = { id: 'self', profileId: 'one', displayName: 'Alex', joinOrder: 1, isHost: false }
    const other = { ...own, id: 'other', profileId: 'two', displayName: 'Blair', joinOrder: 2 }
    let visible = [{ ...game, participants: [own, other] }]
    session = { ...session, accountKey: 'synthetic-player' }
    vi.mocked(getAuthSession).mockResolvedValue(session)
    vi.stubGlobal('fetch', vi.fn(async (path: string) => {
      if (path.endsWith('/groups/')) return jsonResponse(groups)
      if (path.endsWith('/games')) return jsonResponse(visible)
      if (path.endsWith('/access')) return jsonResponse({ role: 'Player', allowedOperations: [] })
      if (path.endsWith('/adjustments')) return jsonResponse({
        version: 1, canAdjust: false, discrepancy: -20,
        totals: [
          { participantId: 'self', hasReturn: true, originalResult: 80, activeAdjustments: -5, correctedResult: 75 },
          { participantId: 'other', hasReturn: true, originalResult: -60, activeAdjustments: 0, correctedResult: -60 },
        ],
        returns: [],
        adjustments: [{
          entryId: 'adjustment-1', participantId: 'self', signedPoints: -5, reason: 'Synthetic recount',
          linkage: 'Independent', returnEntryId: null, actorAccountId: 'synthetic-actor', reversed: false,
        }],
      })
      return new Response(null, { status: 403 })
    }))
    const user = userEvent.setup()
    renderPage()
    expect(await screen.findByText('Blair')).toBeVisible()
    expect(screen.getByText('Read-only game access')).toBeVisible()
    await user.click(screen.getByRole('tab', { name: 'Adjustments' }))
    expect(await screen.findByText(/Synthetic recount/)).toBeVisible()
    expect(screen.getByText(/Alex: original 80.*corrected 75/)).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Record adjustment' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Preview Auto Adjust' })).toBeNull()
    await user.click(screen.getByRole('tab', { name: 'Players' }))
    expect(screen.queryByRole('heading', { name: 'Participant transition preview' })).toBeNull()
    expect(screen.queryByRole('button', { name: /Create immediate game|End game|Add participant|Remove .* from game|Set host/ })).toBeNull()
    visible = [{ ...game, participants: [own] }]
    await act(async () => { await callbacks.get('group-a')!.refresh() })
    expect(screen.queryByText('Blair')).toBeNull()
    expect(screen.getByText('Alex')).toBeVisible()
    visible = []
    await act(async () => { await callbacks.get('group-a')!.refresh() })
    expect(screen.queryByText('Alex')).toBeNull()
    expect(screen.queryByText(/Synthetic recount/)).toBeNull()
    expect(screen.queryByRole('table', { name: 'Immediate game participants' })).toBeNull()
  })

  it('orders the initial load and realtime refresh without waiting for the hub', async () => {
    const firstGames = deferred<Response>()
    let gameRequests = 0
    vi.stubGlobal('fetch', vi.fn((path: string) => {
      if (path.endsWith('/groups/')) return Promise.resolve(jsonResponse(groups))
      if (path.endsWith('/profiles')) return Promise.resolve(jsonResponse([]))
      if (path.endsWith('/games')) {
        gameRequests += 1
        return gameRequests === 1 ? firstGames.promise : Promise.resolve(jsonResponse([{ ...game, state: 'Finalized', rowVersion: 2 }]))
      }
      throw new Error(`Unexpected request: ${path}`)
    }))
    renderPage()
    await waitFor(() => expect(callbacks.has('group-a')).toBe(true))
    let refresh!: Promise<void>
    act(() => { refresh = callbacks.get('group-a')!.refresh() })
    expect(gameRequests).toBe(1)
    await act(async () => { firstGames.resolve(jsonResponse([game])); await refresh })
    expect(await screen.findByRole('heading', { name: 'Finalized · USD 10/200 points' })).toBeVisible()
  })

  it('keeps the newer refreshed game and avoids duplicates when a create response arrives late', async () => {
    const createResponse = deferred<Response>()
    let games = [] as typeof game[]
    vi.stubGlobal('fetch', vi.fn((path: string, init?: RequestInit) => {
      if (path.endsWith('/access')) return Promise.resolve(jsonResponse(organizer))
      if (path.endsWith('/groups/')) return Promise.resolve(jsonResponse(groups))
      if (path.endsWith('/profiles')) return Promise.resolve(jsonResponse([]))
      if (path.endsWith('/games') && init?.method === 'POST') return createResponse.promise
      if (path.endsWith('/games')) return Promise.resolve(jsonResponse(games))
      throw new Error(`Unexpected request: ${path}`)
    }))
    const user = userEvent.setup()
    renderPage()
    await waitFor(() => expect(callbacks.has('group-a')).toBe(true))
    await user.click(await screen.findByRole('button', { name: 'Create immediate game' }))
    games = [{ ...game, state: 'Finalized', rowVersion: 2 }]
    await act(async () => { await callbacks.get('group-a')!.refresh() })
    await act(async () => { createResponse.resolve(jsonResponse(game)); await createResponse.promise })
    expect(await screen.findByRole('heading', { name: 'Finalized · USD 10/200 points' })).toBeVisible()
    await user.click(screen.getByRole('combobox', { name: 'Game' }))
    expect(screen.getAllByRole('option')).toHaveLength(1)
  })

  it('keeps a newly created game when an older list response arrives afterward', async () => {
    const firstGames = deferred<Response>()
    vi.stubGlobal('fetch', vi.fn((path: string, init?: RequestInit) => {
      if (path.endsWith('/access')) return Promise.resolve(jsonResponse(organizer))
      if (path.endsWith('/groups/')) return Promise.resolve(jsonResponse(groups))
      if (path.endsWith('/profiles')) return Promise.resolve(jsonResponse([]))
      if (path.endsWith('/games') && init?.method === 'POST') return Promise.resolve(jsonResponse(game))
      if (path.endsWith('/games')) return firstGames.promise
      throw new Error(`Unexpected request: ${path}`)
    }))
    const user = userEvent.setup()
    renderPage()
    await waitFor(() => expect(callbacks.has('group-a')).toBe(true))
    await user.click(await screen.findByRole('button', { name: 'Create immediate game' }))
    expect(await screen.findByRole('heading', { name: 'Active · USD 10/200 points' })).toBeVisible()
    await act(async () => { firstGames.resolve(jsonResponse([])); await firstGames.promise })
    expect(screen.getByRole('heading', { name: 'Active · USD 10/200 points' })).toBeVisible()
  })

  it('does not replace a newer realtime result with a delayed transition response', async () => {
    const transitionResponse = deferred<Response>()
    let currentGame = game
    vi.stubGlobal('fetch', vi.fn((path: string) => {
      if (path.endsWith('/access')) return Promise.resolve(jsonResponse(organizer))
      if (path.endsWith('/groups/')) return Promise.resolve(jsonResponse(groups))
      if (path.endsWith('/profiles')) return Promise.resolve(jsonResponse([]))
      if (path.endsWith('/games')) return Promise.resolve(jsonResponse([currentGame]))
      if (path.endsWith('/transitions')) return transitionResponse.promise
      throw new Error(`Unexpected request: ${path}`)
    }))
    const user = userEvent.setup()
    renderPage()
    await screen.findByRole('heading', { name: 'Active · USD 10/200 points' })
    await user.click(screen.getByRole('button', { name: 'End game' }))
    await user.click(screen.getByRole('button', { name: 'Confirm' }))
    currentGame = { ...game, state: 'Archived', rowVersion: 3 }
    await act(async () => { await callbacks.get('group-a')!.refresh() })
    await act(async () => {
      transitionResponse.resolve(jsonResponse({ ...game, state: 'Finalized', rowVersion: 2 }))
      await transitionResponse.promise
    })
    expect(await screen.findByRole('heading', { name: 'Archived · USD 10/200 points' })).toBeVisible()
  })

  it('ignores a delayed access change from a previously selected group', async () => {
    vi.stubGlobal('fetch', vi.fn((path: string) => {
      if (path.endsWith('/groups/')) return Promise.resolve(jsonResponse(groups))
      if (path.endsWith('/profiles') || path.endsWith('/games')) return Promise.resolve(jsonResponse([]))
      throw new Error(`Unexpected request: ${path}`)
    }))
    const user = userEvent.setup()
    renderPage()
    await waitFor(() => expect(callbacks.has('group-a')).toBe(true))
    const oldRevocation = callbacks.get('group-a')!.revoked
    await user.click(screen.getByRole('combobox', { name: 'Group' }))
    await user.click(screen.getByRole('option', { name: 'Beta' }))
    await waitFor(() => expect(callbacks.has('group-b')).toBe(true))
    await act(async () => { await oldRevocation() })
    expect(screen.getByRole('combobox', { name: 'Group' })).toHaveTextContent('Beta')
    expect(screen.queryByText(/Your group access changed/)).not.toBeInTheDocument()
  })

  it('clears the roster on access loss even when a stale game refresh finishes later', async () => {
    const pendingGames = deferred<Response>()
    const snapshot = [{ ...game, participants: [
      { id: 'one', profileId: 'linked', displayName: 'Casey', joinOrder: 1, isHost: false },
    ] }]
    let reads = 0
    vi.stubGlobal('fetch', vi.fn(async (path: string) => {
      if (path.endsWith('/groups/')) return jsonResponse(groups)
      if (path.endsWith('/games')) return ++reads === 1 ? jsonResponse(snapshot) : pendingGames.promise
      return new Response(null, { status: 403 })
    }))
    renderPage()
    expect(await screen.findByText('Casey')).toBeVisible()
    const connection = callbacks.get('group-a')!
    const refresh = connection.refresh()
    await waitFor(() => expect(reads).toBe(2))
    await act(async () => { await connection.revoked() })
    expect(screen.queryByText('Casey')).toBeNull()
    expect(screen.getByText(/live updates were interrupted/)).toBeVisible()
    await act(async () => { pendingGames.resolve(jsonResponse(snapshot)); await refresh })
    expect(screen.queryByText('Casey')).toBeNull()
  })

  it('ignores a pending access-change response after sign-out', async () => {
    const groupResponse = deferred<Response>()
    let groupRequests = 0
    vi.stubGlobal('fetch', vi.fn((path: string) => {
      if (path.endsWith('/groups/')) {
        groupRequests += 1
        return groupRequests === 3 ? groupResponse.promise : Promise.resolve(jsonResponse(groups))
      }
      if (path.endsWith('/profiles') || path.endsWith('/games')) return Promise.resolve(jsonResponse([]))
      throw new Error(`Unexpected request: ${path}`)
    }))
    renderPage()
    await waitFor(() => expect(callbacks.has('group-a')).toBe(true))
    await waitFor(() => expect(groupRequests).toBe(2))
    let revoked!: void | Promise<void>
    act(() => { revoked = callbacks.get('group-a')!.revoked() })
    await waitFor(() => expect(groupRequests).toBe(3))
    act(() => { session.signedIn = false; listener() })
    await act(async () => { groupResponse.resolve(jsonResponse(groups)); await revoked })
    await userEvent.click(screen.getByRole('combobox', { name: 'Group' }))
    expect(screen.queryByRole('option', { name: 'Alpha' })).not.toBeInTheDocument()
  })
})
