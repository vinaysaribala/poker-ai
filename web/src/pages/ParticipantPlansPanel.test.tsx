import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { theme } from '../theme'
import { ParticipantPlansPanel } from './ParticipantPlansPanel'

type Game = components['schemas']['GameView']
const game: Game = {
  id: 'game-1', groupId: 'group-1', currencyCode: 'USD', timeZoneId: 'UTC',
  buyInAmount: 10, pointsPerBuyIn: 200, state: 'Active',
  startedAt: '2026-01-01T12:00:00Z', endedAt: null, rowVersion: 4,
  participants: [
    { id: 'person-1', profileId: 'profile-1', displayName: 'Alex', joinOrder: 1, isHost: true },
    { id: 'person-2', profileId: 'profile-2', displayName: 'Blair', joinOrder: 2, isHost: false },
  ],
}
const session: AuthSession = {
  signedIn: true, syncing: false, receivedRedirect: false, accountKey: 'synthetic',
  signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic'),
  subscribe: vi.fn(() => () => {}),
}
const plan: components['schemas']['ParticipantTransitionPlan'] = {
  operation: 'Removal', gameVersion: 4, participantId: 'person-1', profileId: null,
  reason: 'Synthetic reason', requiresReturn: false, requiresFreshReturn: false,
  invalidatesPreview: true, restoredPoints: 0, entriesToReverse: ['entry-1'],
  paidExpensesToReverse: ['expense-1'],
  expensesToRedistribute: [{
    expenseId: 'expense-2', payerParticipantId: 'person-2', minorUnitAmount: 100,
    remainingContributorIds: ['person-2'],
  }],
  preservedAdjustmentIds: ['adjustment-1'], draftProposalIdsToCancel: ['draft-1'],
  instructionIdsToCancel: ['instruction-1'],
}

function jsonResponse(data: unknown, status = 200) {
  return new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
}

function renderPanel(currentGame = game, onGame = vi.fn()) {
  return render(<ThemeProvider theme={theme}>
    <ParticipantPlansPanel game={currentGame} profiles={[]} session={session} onGame={onGame} />
  </ThemeProvider>)
}

async function selectTarget() {
  const user = userEvent.setup()
  await user.click(screen.getByRole('combobox', { name: 'Participant' }))
  await user.click(screen.getByRole('option', { name: 'Alex' }))
  await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Synthetic reason')
  return user
}

beforeEach(() => {
  vi.clearAllMocks()
})

describe('participant transition preview', () => {
  it('sends only an authorized preview and shows reversal, expense and cancellation impacts', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse(plan))
    vi.stubGlobal('fetch', fetchMock)
    renderPanel()
    const user = await selectTarget()
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))

    expect(await screen.findByText('Entries to reverse: entry-1')).toBeVisible()
    expect(screen.getByText('Paid expenses to reverse: expense-1')).toBeVisible()
    expect(screen.getByText(/Expense expense-2: 100 minor units, payer Blair/)).toBeVisible()
    expect(screen.getByText('Adjustments preserved: adjustment-1')).toBeVisible()
    expect(screen.getByText('Draft proposals to cancel: draft-1')).toBeVisible()
    expect(screen.getByText('Instructions to cancel: instruction-1')).toBeVisible()
    expect(fetchMock).toHaveBeenCalledTimes(1)
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('/api/v1/groups/group-1/games/game-1/participant-transition-plans')
    expect(init.method).toBe('POST')
    expect(init.headers).toEqual({ Authorization: 'Bearer synthetic', 'Content-Type': 'application/json' })
    expect(JSON.parse(String(init.body))).toEqual({
      operation: 'Removal', participantId: 'person-1', profileId: null,
      expectedVersion: 4, reason: 'Synthetic reason',
    })
  })

  it('requests a rejoin preview and displays the server validation response', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse({
      errors: { transition: ['Participant lifecycle provenance is unavailable.'] },
    }, 400))
    vi.stubGlobal('fetch', fetchMock)
    renderPanel()
    const user = userEvent.setup()
    await user.click(screen.getByRole('combobox', { name: 'Transition' }))
    await user.click(screen.getByRole('option', { name: 'Rejoin' }))
    await user.click(screen.getByRole('combobox', { name: 'Participant' }))
    await user.click(screen.getByRole('option', { name: 'Alex' }))
    expect(screen.getByRole('button', { name: 'Preview transition' })).toBeDisabled()
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Synthetic rejoin')
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    expect(await screen.findByText('Participant lifecycle provenance is unavailable.')).toBeVisible()
    expect(JSON.parse(String(fetchMock.mock.calls[0][1].body))).toEqual({
      operation: 'Rejoin', participantId: 'person-1', profileId: null,
      expectedVersion: 4, reason: 'Synthetic rejoin',
    })
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('uses a group profile rather than a participant for a late-join preview', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse({
      ...plan, operation: 'LateJoin', participantId: null, profileId: 'profile-3', reason: null,
      entriesToReverse: [], paidExpensesToReverse: [], expensesToRedistribute: [],
      preservedAdjustmentIds: [], draftProposalIdsToCancel: [], instructionIdsToCancel: [],
    }))
    vi.stubGlobal('fetch', fetchMock)
    render(<ThemeProvider theme={theme}>
      <ParticipantPlansPanel game={game} session={session} onGame={vi.fn()}
        profiles={[{ id: 'profile-3', displayName: 'Casey', isAccountless: true, version: 1 }]} />
    </ThemeProvider>)
    const user = userEvent.setup()
    await user.click(screen.getByRole('combobox', { name: 'Transition' }))
    await user.click(screen.getByRole('option', { name: 'Late join' }))
    await user.click(screen.getByRole('combobox', { name: 'Profile to join' }))
    await user.click(screen.getByRole('option', { name: 'Casey' }))
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    expect(await screen.findByText('Entries to reverse: None')).toBeVisible()
    expect(JSON.parse(String(fetchMock.mock.calls[0][1].body))).toEqual({
      operation: 'LateJoin', participantId: null, profileId: 'profile-3', expectedVersion: 4, reason: null,
    })
  })

  it('hides a displayed preview when the game version changes', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(plan)))
    const view = renderPanel()
    const user = await selectTarget()
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    await screen.findByText('Entries to reverse: entry-1')
    view.rerender(<ThemeProvider theme={theme}>
      <ParticipantPlansPanel game={{ ...game, rowVersion: 5 }} profiles={[]} session={session} onGame={vi.fn()} />
    </ThemeProvider>)
    expect(screen.queryByText('Entries to reverse: entry-1')).not.toBeInTheDocument()
    expect(screen.getByText(/The game changed/)).toBeVisible()
  })

  it('rejects a delayed preview after a version change', async () => {
    let resolve!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(done => { resolve = done })))
    const view = renderPanel()
    const user = await selectTarget()
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    view.rerender(<ThemeProvider theme={theme}>
      <ParticipantPlansPanel game={{ ...game, rowVersion: 5 }} profiles={[]} session={session} onGame={vi.fn()} />
    </ThemeProvider>)
    await act(async () => { resolve(jsonResponse(plan)) })
    expect(await screen.findByText(/The game changed/)).toBeVisible()
    expect(screen.queryByText('Entries to reverse: entry-1')).not.toBeInTheDocument()
  })

  it('requires a reload on conflict and surfaces denied plans', async () => {
    const onGame = vi.fn()
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 409 }))
      .mockResolvedValueOnce(jsonResponse({ ...game, rowVersion: 5 }))
      .mockResolvedValueOnce(new Response(null, { status: 403 }))
    vi.stubGlobal('fetch', fetchMock)
    renderPanel(game, onGame)
    const user = await selectTarget()
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    await screen.findByText(/The game changed/)
    expect(screen.getByRole('button', { name: 'Preview transition' })).toBeDisabled()
    await user.click(await screen.findByRole('button', { name: 'Reload game' }))
    await waitFor(() => expect(onGame).toHaveBeenCalledWith({ ...game, rowVersion: 5 }))
    expect(fetchMock.mock.calls[1][1].method).toBeUndefined()
    await user.click(screen.getByRole('button', { name: 'Preview transition' }))
    expect(await screen.findByText('You do not have access to this transition plan.')).toBeVisible()
  })
})
