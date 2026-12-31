import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { AdjustmentsPanel } from './AdjustmentsPanel'

type Game = components['schemas']['GameView']
const game: Game = {
  id: 'game-1', groupId: 'group-1', currencyCode: 'USD', timeZoneId: 'UTC',
  buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
  startedAt: '2026-01-01T00:00:00Z', endedAt: null, rowVersion: 1,
  participants: [
    { id: 'player-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: false },
    { id: 'player-2', profileId: 'profile-2', displayName: 'Blair', joinOrder: 2, isHost: false },
  ],
}
const ledger = {
  version: 1, canAdjust: true, discrepancy: -20,
  totals: [
    { participantId: 'player-1', hasReturn: true, issuedPoints: 200, returnedPoints: 280, originalResult: 80, activeAdjustments: 0, correctedResult: 80 },
    { participantId: 'player-2', hasReturn: true, issuedPoints: 200, returnedPoints: 140, originalResult: -60, activeAdjustments: 0, correctedResult: -60 },
  ],
  returns: [{ entryId: 'return-1', participantId: 'player-1', points: 280, recordedAt: '2026-01-01T00:00:00Z' }],
  adjustments: [],
}
const response = (data: unknown) =>
  new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })

describe('manual adjustments', () => {
  let session: AuthSession
  let posts: Array<{ body: string; key: string | null }>
  let failPost: boolean
  let serverErrorPost: boolean
  let conflictPost: boolean
  let stalePost: boolean
  let autoPostStatus: number | undefined
  let currentLedger: typeof ledger

  beforeEach(() => {
    localStorage.clear()
    posts = []
    failPost = false
    serverErrorPost = false
    conflictPost = false
    stalePost = false
    autoPostStatus = undefined
    currentLedger = ledger
    session = {
      accountKey: 'synthetic-account', signedIn: true, syncing: false, receivedRedirect: false,
      signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic-token'),
      subscribe: vi.fn(() => () => {}),
    }
    Object.defineProperty(navigator, 'locks', {
      configurable: true, value: { request: async (_name: string, action: () => Promise<unknown>) => action() },
    })
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-adjustment-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/adjustments/auto-preview')) return response({
        version: 1, discrepancy: -20, previewToken: 'synthetic-preview-proof',
        lines: [
          { participantId: 'player-1', currentPoints: 80, signedPoints: -20, projectedPoints: 60 },
          { participantId: 'player-2', currentPoints: -60, signedPoints: 0, projectedPoints: -60 },
        ],
      })
      if (url.endsWith('/adjustments/auto-confirm') && init?.method === 'POST') {
        posts.push({ body: String(init.body), key: new Headers(init.headers).get('Idempotency-Key') })
        if (failPost) throw new Error('network unavailable')
        if (serverErrorPost) return new Response(null, { status: 500 })
        if (stalePost) return new Response(JSON.stringify({ type: 'urn:poker-ai:adjustment:stale-uncommitted' }), { status: 409 })
        if (conflictPost) return new Response(JSON.stringify({ type: 'urn:poker-ai:other-conflict' }), { status: 409 })
        if (autoPostStatus) return new Response(null, { status: autoPostStatus })
        return response({ version: 2, adjustments: [{ signedPoints: -20 }] })
      }
      if (url.endsWith('/adjustments') && init?.method === 'POST') {
        posts.push({ body: String(init.body), key: new Headers(init.headers).get('Idempotency-Key') })
        if (failPost) throw new Error('network unavailable')
        if (stalePost) return new Response(JSON.stringify({ type: 'urn:poker-ai:adjustment:stale-uncommitted' }), { status: 409 })
        if (conflictPost) return new Response(JSON.stringify({ type: 'urn:poker-ai:other-conflict' }), { status: 409 })
        return response({ signedPoints: -5 })
      }
      if (url.endsWith('/adjustments')) return response(currentLedger)
      if (url.endsWith('/games/game-1')) return response({ ...game, rowVersion: 2 })
      throw new Error('Unexpected request')
    }))
  })

  async function fillLinkedAdjustment() {
    const user = userEvent.setup()
    expect(await screen.findByText(/Alex: original 80/)).toBeVisible()
    expect(screen.getByText(/Deduction.*maximum 20 points/)).toBeVisible()
    await user.type(screen.getByRole('textbox', { name: 'Whole points' }), '5')
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Synthetic recount')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship' }))
    await user.click(screen.getByRole('option', { name: 'Linked to a specific return' }))
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    await user.click(screen.getByRole('combobox', { name: 'Linked return' }))
    await user.click(screen.getByRole('option', { name: /280 points/ }))
    return user
  }

  async function fillIndependentAdjustment() {
    const user = userEvent.setup()
    expect(await screen.findByText(/Alex: original 80/)).toBeVisible()
    await user.type(screen.getByRole('textbox', { name: 'Whole points' }), '5')
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Synthetic deduction')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship' }))
    await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeEnabled()
    return user
  }

  it('requires explicit provenance and submits unsigned points with the selected return', async () => {
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = await fillLinkedAdjustment()
    await user.click(screen.getByRole('button', { name: 'Record adjustment' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(posts[0].key).toBe('synthetic-adjustment-key')
    expect(JSON.parse(posts[0].body)).toEqual({
      participantId: 'player-1', points: 5, reason: 'Synthetic recount',
      linkage: 'ReturnLinked', returnEntryId: 'return-1', expectedVersion: 1,
    })
    expect(await screen.findByText('Recorded -5 adjustment points.')).toBeVisible()
  })

  it('retries an uncertain write with the original idempotency key and payload', async () => {
    failPost = true
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = await fillLinkedAdjustment()
    await user.click(screen.getByRole('button', { name: 'Record adjustment' }))
    expect(await screen.findByText(/may have been recorded/)).toBeVisible()
    currentLedger = { ...ledger, version: 2 }
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await waitFor(() => expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue(''))
    failPost = false
    await user.click(screen.getByRole('button', { name: 'Retry saved adjustment' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    expect(posts[1]).toEqual(posts[0])
    expect(await screen.findByText('Recorded -5 adjustment points.')).toBeVisible()
  })

  it('clears an unsent draft when the participant changes', async () => {
    currentLedger = {
      ...ledger,
      totals: ledger.totals.map(total => total.participantId === 'player-2'
        ? { ...total, originalResult: 40, correctedResult: 40, returnedPoints: 240 } : total),
    }
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = await fillIndependentAdjustment()
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Blair' }))
    expect(screen.getByRole('textbox', { name: 'Whole points' })).toHaveValue('')
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    expect(posts).toHaveLength(0)
  })

  it('discards the old draft when a refresh changes its version and direction', async () => {
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    await fillIndependentAdjustment()
    currentLedger = {
      ...ledger, version: 2, discrepancy: 20,
      totals: ledger.totals.map(total => total.participantId === 'player-1'
        ? { ...total, originalResult: -80, correctedResult: -80, returnedPoints: 120 }
        : { ...total, originalResult: 100, correctedResult: 100, returnedPoints: 300 }),
    }
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    expect(await screen.findByText(/Credit.*maximum 20 points/)).toBeVisible()
    expect(screen.getByRole('textbox', { name: 'Whole points' })).toHaveValue('')
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    expect(posts).toHaveLength(0)
  })

  it('clears a rejected draft after a conflict and refresh', async () => {
    conflictPost = true
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = await fillIndependentAdjustment()
    currentLedger = { ...ledger, version: 2 }
    await user.click(screen.getByRole('button', { name: 'Record adjustment' }))
    expect(await screen.findByText(/Game changed/)).toBeVisible()
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await waitFor(() => expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue(''))
    expect(screen.getByRole('textbox', { name: 'Whole points' })).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    expect(posts).toHaveLength(1)
  })

  it('does not present a missing return as a final loss or a complete discrepancy', async () => {
    currentLedger = {
      ...ledger,
      totals: ledger.totals.map(total => total.participantId === 'player-2'
        ? { ...total, hasReturn: false, returnedPoints: 0, originalResult: -200, correctedResult: -200 }
        : total),
    }
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    expect(await screen.findByText(/Blair: return not recorded; results unavailable/)).toBeVisible()
    expect(screen.queryByText(/Remaining discrepancy/)).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
  })

  it('shows an unrecorded preview and removes it when the game version changes', async () => {
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    expect(await screen.findByRole('heading', { name: 'Auto Adjust preview — not recorded' })).toBeVisible()
    expect(screen.getByText(/Alex: current 80.*proposed -20.*projected 60/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Confirm Auto Adjust' })).toBeDisabled()
    expect(posts).toHaveLength(0)
    currentLedger = { ...ledger, version: 2 }
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await waitFor(() => expect(screen.queryByText(/proposed -20/)).not.toBeInTheDocument())
    expect(posts).toHaveLength(0)
  })

  it('ignores a preview response that arrives after a newer game version', async () => {
    let resolvePreview!: (value: Response) => void
    const fetchMock = vi.mocked(fetch)
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation((input, init) => String(input).endsWith('/adjustments/auto-preview')
      ? new Promise<Response>(resolve => { resolvePreview = resolve })
      : original(input, init))
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    currentLedger = { ...ledger, version: 2 }
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await act(async () => {
      resolvePreview(response({
        version: 1, discrepancy: -20, previewToken: 'synthetic-preview-proof',
        lines: [{ participantId: 'player-1', currentPoints: 80, signedPoints: -20, projectedPoints: 60 }],
      }))
    })
    expect(screen.queryByText(/proposed -20/)).not.toBeInTheDocument()
    expect(posts).toHaveLength(0)
  })

  it('surfaces lost preview permission without sending a write', async () => {
    const fetchMock = vi.mocked(fetch)
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation((input, init) => String(input).endsWith('/adjustments/auto-preview')
      ? Promise.resolve(new Response(null, { status: 403 }))
      : original(input, init))
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    expect(await screen.findByText(/Adjustment access unavailable/)).toBeVisible()
    expect(screen.queryByRole('heading', { name: /Auto Adjust preview/ })).toBeNull()
    expect(posts).toHaveLength(0)
  })

  it('requires a reason and explicit provenance before confirming the reviewed preview', async () => {
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    await screen.findByRole('heading', { name: 'Auto Adjust preview — not recorded' })
    const confirm = screen.getByRole('button', { name: 'Confirm Auto Adjust' })
    expect(confirm).toBeDisabled()
    await user.type(screen.getByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
    await user.click(screen.getByRole('option', { name: 'Linked to a specific return' }))
    expect(confirm).toBeDisabled()
    await user.click(screen.getByRole('combobox', { name: 'Linked return for Alex' }))
    await user.click(screen.getByRole('option', { name: /280 points/ }))
    expect(confirm).toBeEnabled()
    expect(posts).toHaveLength(0)
    await user.click(confirm)
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toEqual({
      previewToken: 'synthetic-preview-proof', expectedVersion: 1, reason: 'Synthetic review',
      links: [{ participantId: 'player-1', linkage: 'ReturnLinked', returnEntryId: 'return-1' }],
    })
    expect(await screen.findByText('Recorded automatic adjustments: 1.')).toBeVisible()
  })

  it.each(['network', 'server'])('retries an automatic confirmation after a %s error with its exact saved payload and key', async failure => {
    failPost = failure === 'network'
    serverErrorPost = failure === 'server'
    const onGame = vi.fn()
    const { rerender } = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    await screen.findByRole('heading', { name: 'Auto Adjust preview — not recorded' })
    await user.type(screen.getByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
    await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
    await user.click(screen.getByRole('button', { name: 'Confirm Auto Adjust' }))
    expect(await screen.findByText(/may have been recorded/)).toBeVisible()
    const pendingKey = 'poker.pending-adjustment:' + JSON.stringify(['synthetic-account', 'group-1', 'game-1'])
    expect(localStorage.getItem(pendingKey)).not.toBeNull()
    currentLedger = { ...ledger, version: 2 }
    rerender(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    failPost = false
    serverErrorPost = false
    await user.click(screen.getByRole('button', { name: 'Retry saved adjustment' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    expect(posts[1]).toEqual(posts[0])
    expect(await screen.findByText('Recorded automatic adjustments: 1.')).toBeVisible()
    expect(localStorage.getItem(pendingKey)).toBeNull()
    expect(screen.queryByRole('button', { name: 'Retry saved adjustment' })).toBeNull()
  })

  it.each([400, 403, 409])('preserves an uncertain automatic confirmation after retry returns %s', async status => {
    serverErrorPost = true
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    await user.type(await screen.findByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
    await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
    await user.click(screen.getByRole('button', { name: 'Confirm Auto Adjust' }))
    expect(await screen.findByText(/may have been recorded/)).toBeVisible()
    const pendingKey = 'poker.pending-adjustment:' + JSON.stringify(['synthetic-account', 'group-1', 'game-1'])
    const saved = localStorage.getItem(pendingKey)
    expect(saved).not.toBeNull()
    serverErrorPost = false
    autoPostStatus = status
    await waitFor(() => expect(screen.getByRole('button', { name: 'Retry saved adjustment' })).toBeEnabled())
    await user.click(await screen.findByRole('button', { name: 'Retry saved adjustment' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    await waitFor(() => expect(screen.getByRole('button', { name: 'Retry saved adjustment' })).toBeEnabled())
    expect(posts[1]).toEqual(posts[0])
    expect(localStorage.getItem(pendingKey)).toBe(saved)
    expect(screen.getByText(/may have been recorded/)).toBeVisible()
    autoPostStatus = undefined
    await user.click(screen.getByRole('button', { name: 'Retry saved adjustment' }))
    expect(await screen.findByText('Recorded automatic adjustments: 1.')).toBeVisible()
    expect(posts[2]).toEqual(posts[0])
    expect(localStorage.getItem(pendingKey)).toBeNull()
  })

  it.each(['manual', 'auto'] as const)('clears only a definitively stale saved %s request after reload', async kind => {
    failPost = true
    const onGame = vi.fn()
    const first = render(<AdjustmentsPanel game={game} session={session} onGame={onGame} />)
    const user = userEvent.setup()
    if (kind === 'manual') {
      await fillIndependentAdjustment()
      await user.click(screen.getByRole('button', { name: 'Record adjustment' }))
    } else {
      await screen.findByText(/Alex: original 80/)
      await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
      await user.type(await screen.findByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
      await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
      await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
      await user.click(screen.getByRole('button', { name: 'Confirm Auto Adjust' }))
    }
    expect(await screen.findByText(/may have been recorded/)).toBeVisible()
    const pendingKey = 'poker.pending-adjustment:' + JSON.stringify(['synthetic-account', 'group-1', 'game-1'])
    expect(localStorage.getItem(pendingKey)).not.toBeNull()
    first.unmount()

    failPost = false
    stalePost = true
    currentLedger = { ...ledger, version: 2 }
    const second = render(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await user.click(await screen.findByRole('button', { name: 'Retry saved adjustment' }))
    expect(await screen.findByText(/saved adjustment was not recorded/)).toBeVisible()
    expect(posts).toHaveLength(2)
    expect(posts[1]).toEqual(posts[0])
    expect(localStorage.getItem(pendingKey)).toBeNull()
    expect(screen.queryByRole('button', { name: 'Retry saved adjustment' })).toBeNull()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Preview Auto Adjust' })).toBeEnabled())
    expect(screen.getByRole('textbox', { name: 'Reason' })).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
    second.unmount()

    render(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={onGame} />)
    await screen.findByText(/Alex: original 80/)
    expect(screen.queryByRole('button', { name: 'Retry saved adjustment' })).toBeNull()
    expect(screen.getByRole('button', { name: 'Preview Auto Adjust' })).toBeEnabled()
  })

  it('retains a saved manual request after an ambiguous conflict', async () => {
    failPost = true
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = await fillIndependentAdjustment()
    await user.click(screen.getByRole('button', { name: 'Record adjustment' }))
    expect(await screen.findByText(/may have been recorded/)).toBeVisible()
    const pendingKey = 'poker.pending-adjustment:' + JSON.stringify(['synthetic-account', 'group-1', 'game-1'])
    const saved = localStorage.getItem(pendingKey)
    failPost = false
    conflictPost = true
    await waitFor(() => expect(screen.getByRole('button', { name: 'Retry saved adjustment' })).toBeEnabled())
    await user.click(screen.getByRole('button', { name: 'Retry saved adjustment' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    expect(posts[1]).toEqual(posts[0])
    expect(localStorage.getItem(pendingKey)).toBe(saved)
    expect(screen.getByText(/may have been recorded/)).toBeVisible()
  })

  it('blocks new adjustments when the game cannot be refreshed after a stale retry', async () => {
    const pendingKey = 'poker.pending-adjustment:' + JSON.stringify(['synthetic-account', 'group-1', 'game-1'])
    localStorage.setItem(pendingKey, JSON.stringify({
      key: 'synthetic-adjustment-key',
      body: { participantId: 'player-1', points: 5, reason: 'Synthetic',
        linkage: 'Independent', returnEntryId: null, expectedVersion: 1 },
    }))
    stalePost = true
    currentLedger = { ...ledger, version: 2 }
    const fetchMock = vi.mocked(fetch)
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation((input, init) => String(input).endsWith('/games/game-1')
      ? Promise.reject(new Error('game refresh unavailable'))
      : original(input, init))
    render(<AdjustmentsPanel game={{ ...game, rowVersion: 2 }} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Retry saved adjustment' }))
    expect(await screen.findByText(/Could not refresh the game/)).toBeVisible()
    expect(localStorage.getItem(pendingKey)).toBeNull()
    await screen.findByText(/Alex: original 80/)
    expect(screen.getByRole('button', { name: 'Preview Auto Adjust' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Record adjustment' })).toBeDisabled()
  })

  it('clears a first automatic confirmation that is rejected before an uncertain outcome', async () => {
    autoPostStatus = 400
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    await user.type(await screen.findByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
    await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
    await user.click(screen.getByRole('button', { name: 'Confirm Auto Adjust' }))
    expect(await screen.findByText('Check the adjustment values.')).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Retry saved adjustment' })).toBeNull()
    expect(localStorage.length).toBe(0)
  })

  it('discards an automatic confirmation rejected as stale', async () => {
    conflictPost = true
    render(<AdjustmentsPanel game={game} session={session} onGame={vi.fn()} />)
    const user = userEvent.setup()
    await screen.findByText(/Alex: original 80/)
    await user.click(screen.getByRole('button', { name: 'Preview Auto Adjust' }))
    await screen.findByRole('heading', { name: 'Auto Adjust preview — not recorded' })
    await user.type(screen.getByRole('textbox', { name: 'Auto Adjust reason' }), 'Synthetic review')
    await user.click(screen.getByRole('combobox', { name: 'Adjustment relationship for Alex' }))
    await user.click(screen.getByRole('option', { name: 'Independent of a return' }))
    await user.click(screen.getByRole('button', { name: 'Confirm Auto Adjust' }))
    expect(await screen.findByText(/Game changed/)).toBeVisible()
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Retry saved adjustment' })).toBeNull())
    expect(screen.queryByRole('heading', { name: 'Auto Adjust preview — not recorded' })).toBeNull()
    expect(posts).toHaveLength(1)
  })
})
