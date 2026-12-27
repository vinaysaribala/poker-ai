import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { ExpensesPanel } from './ExpensesPanel'

type Game = components['schemas']['GameView']
const game: Game = {
  id: 'game-1', groupId: 'group-1', currencyCode: 'USD', timeZoneId: 'UTC',
  buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
  startedAt: '2026-01-01T00:00:00Z', endedAt: null, rowVersion: 1,
  participants: [
    { id: 'payer', profileId: 'p1', displayName: 'Alex', joinOrder: 1, isHost: true },
    { id: 'other', profileId: 'p2', displayName: 'Blair', joinOrder: 2, isHost: false },
  ],
}

function response(data: unknown) {
  return new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })
}

describe('expense editor', () => {
  let session: AuthSession
  let loseFirstResponse: boolean
  let ledgerVersion: number
  const posts: Array<{ body: string; key: string | null }> = []

  beforeEach(() => {
    localStorage.clear()
    posts.length = 0
    loseFirstResponse = false
    ledgerVersion = 1
    session = {
      accountKey: 'synthetic-account', signedIn: true, syncing: false, receivedRedirect: false,
      signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic-token'),
      subscribe: vi.fn(() => () => {}),
    }
    Object.defineProperty(navigator, 'locks', {
      configurable: true,
      value: { request: async (_name: string, action: () => Promise<unknown>) => action() },
    })
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-expense-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/expenses') && init?.method === 'POST') {
        posts.push({ body: String(init.body), key: new Headers(init.headers).get('Idempotency-Key') })
        if (loseFirstResponse && posts.length === 1) throw new Error('Synthetic connection loss')
        return response({ entryId: 'expense-1', amount: '60.00', currencyCode: 'USD', version: 2 })
      }
      if (url.endsWith('/expenses')) return response({ version: ledgerVersion, canManage: true, expenses: [] })
      if (url.endsWith('/games/game-1')) return response(game)
      throw new Error(`Unexpected request: ${url}`)
    }))
  })

  async function fillExpense() {
    const user = userEvent.setup()
    await user.click(await screen.findByRole('combobox', { name: 'Expense payer' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    await user.click(screen.getByRole('checkbox', { name: 'Blair' }))
    await user.type(screen.getByRole('textbox', { name: 'Expense amount' }), '60.00')
    await user.type(screen.getByRole('textbox', { name: 'Expense description' }), 'Synthetic snacks')
    await user.type(screen.getByRole('textbox', { name: 'Expense category' }), 'Food')
    await user.type(screen.getByRole('textbox', { name: 'Expense note' }), 'Synthetic note')
    return user
  }

  it('keeps the payer included, validates exact currency input, and submits selected contributors', async () => {
    const user = userEvent.setup()
    render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    await user.click(await screen.findByRole('combobox', { name: 'Expense payer' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    expect(screen.getByRole('checkbox', { name: 'Alex' })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: 'Alex' })).toBeDisabled()
    await user.click(screen.getByRole('checkbox', { name: 'Blair' }))
    await user.type(screen.getByRole('textbox', { name: 'Expense amount' }), '60.001')
    await user.type(screen.getByRole('textbox', { name: 'Expense description' }), 'Synthetic snacks')
    expect(screen.getByRole('button', { name: 'Record expense' })).toBeDisabled()
    await user.clear(screen.getByRole('textbox', { name: 'Expense amount' }))
    await user.type(screen.getByRole('textbox', { name: 'Expense amount' }), '60.00')
    await user.click(screen.getByRole('button', { name: 'Record expense' }))

    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toEqual({
      amount: '60.00', description: 'Synthetic snacks', category: null, note: null,
      payerParticipantId: 'payer', contributorParticipantIds: ['other'], expectedVersion: 1,
    })
    expect(posts[0].key).toBe('synthetic-expense-key')
    expect(await screen.findByText('Recorded USD 60.00.')).toBeVisible()
    expect(localStorage.length).toBe(0)
  })

  it('clears the recorded confirmation when a reversal arrives before the game refresh', async () => {
    const view = render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    const user = await fillExpense()
    await user.click(screen.getByRole('button', { name: 'Record expense' }))
    expect(await screen.findByText('Recorded USD 60.00.')).toBeVisible()
    ledgerVersion = 3
    view.rerender(<ExpensesPanel game={{ ...game, rowVersion: 2 }} session={session}
      onGame={vi.fn()} onAvailabilityChange={vi.fn()} reversalVersion={3} />)
    expect(screen.queryByText('Recorded USD 60.00.')).not.toBeInTheDocument()
    await screen.findByText('Refresh the game before recording another expense.')
  })

  it('retains the original command across remount after a lost response and retries it unchanged', async () => {
    loseFirstResponse = true
    const view = render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    const user = await fillExpense()
    await user.click(screen.getByRole('button', { name: 'Record expense' }))
    expect(await screen.findByRole('button', { name: 'Retry same expense' })).toBeVisible()
    expect(localStorage.length).toBe(1)
    view.unmount()

    render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    await user.click(await screen.findByRole('button', { name: 'Retry same expense' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    expect(posts[1]).toEqual(posts[0])
    expect(await screen.findByText('Recorded USD 60.00.')).toBeVisible()
    expect(localStorage.length).toBe(0)
  })

  it('requires explicit review of removed contributors before submitting the revised split', async () => {
    const view = render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    const user = await fillExpense()
    ledgerVersion = 2
    const updatedGame = { ...game, rowVersion: 2, participants: [game.participants[0]] }
    view.rerender(<ExpensesPanel game={updatedGame} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)

    expect(await screen.findByText(/Accepting removes contributors no longer in the game/)).toBeVisible()
    const record = await screen.findByRole('button', { name: 'Record expense' })
    expect(record).toBeDisabled()
    fireEvent.submit(record.closest('form')!)
    expect(posts).toHaveLength(0)

    ledgerVersion = 3
    view.rerender(<ExpensesPanel game={{ ...game, rowVersion: 3 }} session={session}
      onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    expect(await screen.findByRole('button', { name: 'Review updated contributors' })).toBeVisible()
    expect(await screen.findByRole('button', { name: 'Record expense' })).toBeDisabled()

    ledgerVersion = 4
    view.rerender(<ExpensesPanel game={{ ...updatedGame, rowVersion: 4 }} session={session}
      onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    await user.click(await screen.findByRole('button', { name: 'Review updated contributors' }))
    await user.click(await screen.findByRole('button', { name: 'Record expense' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toMatchObject({
      payerParticipantId: 'payer', contributorParticipantIds: [], expectedVersion: 4,
    })
  })

  it('requires a new payer after reviewing a removed payer', async () => {
    const view = render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    const user = await fillExpense()
    ledgerVersion = 2
    view.rerender(<ExpensesPanel game={{ ...game, rowVersion: 2, participants: [game.participants[1]] }}
      session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    await user.click(await screen.findByRole('button', { name: 'Review updated contributors' }))
    expect(await screen.findByRole('button', { name: 'Record expense' })).toBeDisabled()
    expect(posts).toHaveLength(0)
    await user.click(screen.getByRole('combobox', { name: 'Expense payer' }))
    await user.click(screen.getByRole('option', { name: 'Blair' }))
    await user.click(screen.getByRole('button', { name: 'Record expense' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toMatchObject({
      payerParticipantId: 'other', contributorParticipantIds: [], expectedVersion: 2,
    })
  })

  it('never sends when retry details cannot be saved', async () => {
    Object.defineProperty(navigator, 'locks', { configurable: true, value: undefined })
    render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    const user = await fillExpense()
    await user.click(screen.getByRole('button', { name: 'Record expense' }))
    expect(await screen.findByText('Cannot save retry details. No expense was sent.')).toBeVisible()
    expect(posts).toHaveLength(0)
  })

  it('surfaces an expired session instead of hiding the expense panel', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 401 })))
    render(<ExpensesPanel game={game} session={session} onGame={vi.fn()} onAvailabilityChange={vi.fn()} />)
    expect(await screen.findByText('Expense access unavailable. Check your permissions.')).toBeVisible()
  })

  it('notifies the game navigator when expense access is no longer visible', async () => {
    vi.stubGlobal('fetch', vi.fn(async () => new Response(null, { status: 404 })))
    const onAvailabilityChange = vi.fn()
    const { container } = render(<ExpensesPanel game={game} session={session}
      onGame={vi.fn()} onAvailabilityChange={onAvailabilityChange} />)

    await waitFor(() => expect(onAvailabilityChange).toHaveBeenLastCalledWith(false))
    expect(container).toBeEmptyDOMElement()
  })
})
