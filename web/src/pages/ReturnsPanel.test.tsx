import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthSession } from '../auth/authClient'
import type { components } from '../../../contracts/generated/poker-api-v1'
import { ReturnsPanel } from './ReturnsPanel'

type Game = components['schemas']['GameView']

const game: Game = {
  id: 'game-1',
  groupId: 'group-1',
  currencyCode: 'USD',
  timeZoneId: 'UTC',
  buyInAmount: 10,
  pointsPerBuyIn: 300,
  state: 'Active',
  startedAt: '2026-01-01T00:00:00Z',
  endedAt: null,
  rowVersion: 1,
  participants: [{ id: 'participant-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: false }],
}

const secondParticipant = {
  id: 'participant-2',
  profileId: 'profile-2',
  displayName: 'Blair',
  joinOrder: 2,
  isHost: false,
}

const twoPlayerGame: Game = {
  ...game,
  participants: [...game.participants, secondParticipant],
}

const ledger = {
  version: 1,
  canRecord: true,
  totals: [{
    participantId: 'participant-1',
    hasRecordedReturn: true,
    points: 100,
    buyInUnits: '0.3333',
    isApproximate: true,
  }],
}

const twoPlayerLedger = {
  ...ledger,
  totals: [
    ...ledger.totals,
    {
      participantId: 'participant-2',
      hasRecordedReturn: false,
      points: 0,
      buyInUnits: '0',
      isApproximate: false,
    },
  ],
}

function response(data: unknown) {
  return new Response(JSON.stringify(data), { headers: { 'Content-Type': 'application/json' } })
}

describe('returns panel precision', () => {
  const posts: Array<{ body: string; key: string | null }> = []
  let session: AuthSession
  let currentLedger: typeof ledger | typeof twoPlayerLedger

  beforeEach(() => {
    localStorage.clear()
    posts.length = 0
    currentLedger = ledger
    session = {
      accountKey: 'synthetic-account',
      signedIn: true,
      syncing: false,
      receivedRedirect: false,
      signIn: vi.fn(),
      signOut: vi.fn(),
      getAccessToken: vi.fn().mockResolvedValue('synthetic-token'),
      subscribe: vi.fn(() => () => {}),
    }
    Object.defineProperty(navigator, 'locks', {
      configurable: true,
      value: { request: async (_name: string, action: () => Promise<unknown>) => action() },
    })
    vi.stubGlobal('crypto', { randomUUID: () => 'synthetic-return-key' })
    vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/returns') && init?.method === 'POST') {
        const body = JSON.parse(String(init.body))
        posts.push({
          body: String(init.body),
          key: new Headers(init.headers).get('Idempotency-Key'),
        })
        currentLedger = {
          ...currentLedger,
          version: body.expectedVersion + 1,
          totals: currentLedger.totals.map(total => total.participantId === body.participantId
            ? { ...total, hasRecordedReturn: true, points: body.points, isApproximate: false }
            : total),
        }
        return response({
          entryId: 'entry-1',
          participantId: body.participantId,
          points: body.points,
          buyInUnits: '0',
          isApproximate: false,
          recordedAt: '2026-01-01T00:00:00Z',
          version: body.expectedVersion + 1,
        })
      }
      if (url.endsWith('/returns')) return response(currentLedger)
      if (url.endsWith('/games/game-1')) return response({ ...game, rowVersion: 2 })
      throw new Error(`Unexpected request: ${url}`)
    }))
  })

  it('rejects repeating buy-in units and submits only an exact whole-point conversion', async () => {
    const user = userEvent.setup()
    render(<ReturnsPanel game={game} session={session} onGame={vi.fn()} />)
    expect(await screen.findByText(/100 points returned · ≈0\.3333 buy-ins/)).toBeVisible()

    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))
    const input = screen.getByRole('textbox', { name: 'Returned buy-in units' })
    await user.clear(input)
    await user.type(input, '0.3333')
    expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()

    await user.clear(input)
    await user.type(input, '0.34')
    expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()
    await user.click(screen.getByRole('combobox', { name: 'Return purpose' }))
    await user.click(screen.getByRole('option', { name: 'Other return' }))
    expect(screen.getByRole('button', { name: 'Record return' })).toBeEnabled()
    await user.click(screen.getByRole('button', { name: 'Record return' }))

    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toEqual({
      participantId: 'participant-1',
      points: 102,
      buyInUnits: null,
      expectedVersion: 1,
      purpose: 'Other',
    })
    expect(posts[0].key).toBe('synthetic-return-key')
  })

  it('records an explicit zero as an exact point return', async () => {
    currentLedger = {
      ...ledger,
      totals: ledger.totals.map(total => ({
        ...total,
        hasRecordedReturn: false,
        points: 0,
        buyInUnits: '0',
        isApproximate: false,
      })),
    }
    const user = userEvent.setup()
    render(<ReturnsPanel game={game} session={session} onGame={vi.fn()} />)
    expect(await screen.findByText(/Return not recorded/)).toBeVisible()
    const input = screen.getByRole('textbox', { name: 'Returned points' })
    expect(input).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()

    await user.type(input, '0')
    await user.click(screen.getByRole('combobox', { name: 'Return purpose' }))
    await user.click(screen.getByRole('option', { name: 'Early departure' }))
    await user.click(screen.getByRole('button', { name: 'Record return' }))

    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toMatchObject({
      participantId: 'participant-1',
      points: 0,
      expectedVersion: 1,
      purpose: 'EarlyDeparture',
    })
    expect(screen.getByText('Recorded 0 points · 0 buy-ins')).toBeVisible()
    expect(await screen.findByText(/0 points returned · 0 buy-ins/)).toBeVisible()
    expect(input).toHaveValue('')
  })

  it('clears a points draft when selecting another participant', async () => {
    currentLedger = twoPlayerLedger
    const user = userEvent.setup()
    render(<ReturnsPanel game={twoPlayerGame} session={session} onGame={vi.fn()} />)

    const input = await screen.findByRole('textbox', { name: 'Returned points' })
    await user.type(input, '850')
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(await screen.findByRole('option', { name: 'Blair' }))

    expect(input).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()
    await user.type(input, '3')
    await user.click(screen.getByRole('combobox', { name: 'Return purpose' }))
    await user.click(screen.getByRole('option', { name: 'Other return' }))
    await user.click(screen.getByRole('button', { name: 'Record return' }))

    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toMatchObject({
      participantId: 'participant-2',
      points: 3,
    })
  })

  it('clears a buy-in-unit draft when selecting another participant', async () => {
    currentLedger = twoPlayerLedger
    const user = userEvent.setup()
    render(<ReturnsPanel game={twoPlayerGame} session={session} onGame={vi.fn()} />)

    await user.click(await screen.findByRole('radio', { name: 'Buy-in units' }))
    const input = screen.getByRole('textbox', { name: 'Returned buy-in units' })
    await user.type(input, '2')
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(await screen.findByRole('option', { name: 'Blair' }))

    expect(input).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()
    await user.type(input, '1.5')
    await user.click(screen.getByRole('combobox', { name: 'Return purpose' }))
    await user.click(screen.getByRole('option', { name: 'Other return' }))
    await user.click(screen.getByRole('button', { name: 'Record return' }))

    await waitFor(() => expect(posts).toHaveLength(1))
    expect(JSON.parse(posts[0].body)).toMatchObject({
      participantId: 'participant-2',
      points: 450,
    })
  })

  it('clears the draft when the selected participant is removed', async () => {
    currentLedger = twoPlayerLedger
    const user = userEvent.setup()
    const view = render(<ReturnsPanel game={twoPlayerGame} session={session} onGame={vi.fn()} />)
    const input = await screen.findByRole('textbox', { name: 'Returned points' })
    await user.type(input, '850')

    currentLedger = {
      ...twoPlayerLedger,
      version: 2,
      totals: twoPlayerLedger.totals.filter(total => total.participantId === 'participant-2'),
    }
    view.rerender(<ReturnsPanel
      game={{ ...twoPlayerGame, rowVersion: 2, participants: [secondParticipant] }}
      session={session}
      onGame={vi.fn()}
    />)

    await waitFor(() => {
      expect(screen.getByRole('textbox', { name: 'Returned points' })).toHaveValue('')
      expect(screen.getByRole('button', { name: 'Record return' })).toBeDisabled()
      expect(screen.getByRole('combobox', { name: 'Participant' })).toHaveTextContent('Blair')
    })
    expect(posts).toHaveLength(0)
  })

  it('recovers the same command after a lost response and remount', async () => {
    let postCount = 0
    vi.mocked(fetch).mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      if (url.endsWith('/returns') && init?.method === 'POST') {
        postCount++
        posts.push({
          body: String(init.body),
          key: new Headers(init.headers).get('Idempotency-Key'),
        })
        if (postCount === 1) throw new TypeError('synthetic response lost')
        const body = JSON.parse(String(init.body))
        currentLedger = {
          ...currentLedger,
          version: body.expectedVersion + 1,
          totals: currentLedger.totals.map(total => total.participantId === body.participantId
            ? { ...total, hasRecordedReturn: true, points: body.points, isApproximate: false }
            : total),
        }
        return response({
          entryId: 'entry-1',
          participantId: body.participantId,
          points: body.points,
          buyInUnits: '0',
          isApproximate: false,
          recordedAt: '2026-01-01T00:00:00Z',
          version: body.expectedVersion + 1,
        })
      }
      if (url.endsWith('/returns')) return response(currentLedger)
      if (url.endsWith('/games/game-1')) return response({ ...game, rowVersion: 2 })
      throw new Error(`Unexpected request: ${url}`)
    })

    const user = userEvent.setup()
    const first = render(<ReturnsPanel game={game} session={session} onGame={vi.fn()} />)
    await user.type(await screen.findByRole('textbox', { name: 'Returned points' }), '0')
    await user.click(screen.getByRole('combobox', { name: 'Return purpose' }))
    await user.click(screen.getByRole('option', { name: 'Other return' }))
    await user.click(screen.getByRole('button', { name: 'Record return' }))
    expect(await screen.findByText(/Could not confirm the return/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Retry same return' })).toBeVisible()
    const original = posts[0]
    first.unmount()

    render(<ReturnsPanel game={game} session={session} onGame={vi.fn()} />)
    await user.click(await screen.findByRole('button', { name: 'Retry same return' }))
    await waitFor(() => expect(posts).toHaveLength(2))
    expect(posts[1]).toEqual(original)
    expect(screen.getByText('Recorded 0 points · 0 buy-ins')).toBeVisible()
  })

  it('retries a saved legacy command without inventing a purpose', async () => {
    const body = { participantId: 'participant-1', points: 0, buyInUnits: null, expectedVersion: 1 }
    const scope = 'poker.pending-return:' + JSON.stringify(['synthetic-account', game.groupId, game.id])
    localStorage.setItem(scope, JSON.stringify({ key: 'legacy-key', body }))
    const user = userEvent.setup()
    render(<ReturnsPanel game={game} session={session} onGame={vi.fn()} />)
    await user.click(await screen.findByRole('button', { name: 'Retry same return' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(posts[0].key).toBe('legacy-key')
    expect(JSON.parse(posts[0].body)).toEqual(body)
  })
})
