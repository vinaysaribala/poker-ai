import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthSession } from '../auth/authClient'
import { getAuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { theme } from '../theme'
import InvitationsPage, { InvitationAcceptanceForm } from './Invitations'
import { InvitationManager } from './InvitationManager'

vi.mock('../auth/authClient', () => ({ getAuthSession: vi.fn() }))
vi.mock('../auth/authConfig', () => ({ readAuthConfig: vi.fn() }))

function session(): AuthSession {
  return {
    signedIn: true, syncing: false, receivedRedirect: false, accountKey: 'synthetic-applicant',
    signIn: vi.fn(), signOut: vi.fn(), getAccessToken: vi.fn().mockResolvedValue('synthetic-token'),
    subscribe: listener => { listener(); return () => {} },
  }
}

function show(element: React.ReactNode) {
  return render(<ThemeProvider theme={theme}><MemoryRouter>{element}</MemoryRouter></ThemeProvider>)
}
function json(data: unknown, status = 200) {
  return new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
}
const management = {
  requireEmailApproval: false,
  invitations: [],
  requests: [{ id: 'claim-id', applicantAccountId: 'applicant-id', profileName: 'Synthetic Player',
    profileId: 'profile-id', profileVersion: 1, expiresAt: '2027-01-03T00:00:00Z' }],
}

beforeEach(() => {
  vi.clearAllMocks()
  window.history.replaceState(null, '', '/invitations')
  vi.mocked(readAuthConfig).mockReturnValue({
    valid: true,
    config: { clientId: 'synthetic', tenantId: 'synthetic', authority: 'https://example.invalid',
      redirectUri: 'http://localhost:5173/auth/callback', apiScope: 'api://synthetic/access' },
  })
})

describe('local invitations', () => {
  it('does not redeem a fragment automatically and requires a separate explicit account-bound email proof', async () => {
    window.history.replaceState(null, '', '/invitations#synthetic-invitation')
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(json({ requestId: 'request-id', state: 'AwaitingEmailProof' }))
      .mockResolvedValueOnce(json({ requestId: 'request-id', state: 'Accepted' }))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<InvitationAcceptanceForm session={session()} />)
    expect(window.location.hash).toBe('')
    expect(fetchMock).not.toHaveBeenCalled()
    await user.click(screen.getByRole('button', { name: 'Accept invitation' }))
    expect(await screen.findByText(/Email verification required/)).toBeVisible()
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ token: 'synthetic-invitation', claimProfile: false })
    await user.type(screen.getByLabelText(/^Email proof token/), 'separate-proof')
    await user.click(screen.getByRole('button', { name: 'Verify invitation email' }))
    expect(await screen.findByText(/Membership accepted/)).toBeVisible()
    expect(JSON.parse(fetchMock.mock.calls[1][1].body)).toEqual({ requestId: 'request-id', token: 'separate-proof' })
    expect(screen.queryByLabelText(/^Email proof token/)).not.toBeInTheDocument()
  })

  it('does not submit after an account switch while acquiring a token', async () => {
    let resolveToken!: (token: string) => void
    const current = session()
    let account = 'first-account'
    Object.defineProperty(current, 'accountKey', { get: () => account })
    vi.mocked(current.getAccessToken).mockReturnValue(new Promise(resolve => { resolveToken = resolve }))
    const fetchMock = vi.fn()
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<InvitationAcceptanceForm session={current} />)
    await user.type(screen.getByLabelText(/^Invitation token/), 'synthetic-token')
    await user.click(screen.getByRole('button', { name: 'Accept invitation' }))
    account = 'second-account'
    await act(async () => { resolveToken('different-account-token') })
    expect(await screen.findByText(/identity session changed/)).toBeVisible()
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('clears private form state when the same session object changes accounts', async () => {
    const current = session()
    let account = 'first-account'
    let notify: (error?: Error) => void = () => {}
    Object.defineProperty(current, 'accountKey', { get: () => account })
    current.subscribe = listener => { notify = listener; listener(); return () => {} }
    vi.mocked(getAuthSession).mockResolvedValue(current)
    const user = userEvent.setup()
    show(<InvitationsPage />)
    await user.type(await screen.findByLabelText(/^Invitation token/), 'private-first-account-token')
    account = 'second-account'
    act(() => notify())
    expect(screen.getByLabelText(/^Invitation token/)).toHaveValue('')
    expect(screen.getByLabelText(/^Email verification request ID/)).toHaveValue('')
  })

  it('requires explicit manager identity verification before approving a profile claim', async () => {
    const fetchMock = vi.fn(async (_path: string, init?: RequestInit) =>
      init?.method === 'POST'
        ? json({ requestId: 'claim-id', state: 'Accepted' })
        : json(management))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<InvitationManager session={session()} groupId="group-id" profiles={[]} isOwner={false}
      settingsVersion={1} onPolicyUpdated={vi.fn()} />)
    const approve = await screen.findByRole('button', { name: 'Approve request' })
    expect(approve).toBeDisabled()
    expect(screen.queryByLabelText('Require approval for email membership')).not.toBeInTheDocument()
    await user.click(screen.getByLabelText('I verified the identity for Synthetic Player'))
    await user.click(approve)
    await waitFor(() => expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(true))
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(call[0]).toBe('/api/v1/groups/group-id/invitations/requests/claim-id/decision')
    expect(JSON.parse(String(call[1]?.body))).toEqual({
      approve: true, identityVerified: true, profileId: 'profile-id', profileVersion: 1,
    })
  })

  it('distinguishes duplicate profiles and clears verification when a reviewed profile changes', async () => {
    let current = management
    vi.stubGlobal('fetch', vi.fn(async () => json(current)))
    const user = userEvent.setup()
    show(<InvitationManager session={session()} groupId="group-id" isOwner={false} settingsVersion={1}
      onPolicyUpdated={vi.fn()} profiles={[
        { id: 'profile-id', displayName: 'Synthetic Player', isAccountless: true, version: 1 },
        { id: 'second-profile', displayName: 'Synthetic Player', isAccountless: true, version: 1 },
      ]} />)
    const picker = await screen.findByLabelText('Optional profile claim')
    expect(picker).toHaveTextContent('Membership only')
    await user.click(picker)
    expect(screen.getByRole('option', { name: 'Synthetic Player (profile-id)' })).toBeVisible()
    expect(screen.getByRole('option', { name: 'Synthetic Player (second-profile)' })).toBeVisible()
    await user.click(screen.getByRole('option', { name: 'Synthetic Player (profile-id)' }))
    expect(picker).toHaveTextContent('Synthetic Player (profile-id)')
    await user.click(picker)
    await user.click(screen.getByRole('option', { name: 'Membership only' }))
    expect(picker).toHaveTextContent('Membership only')
    await user.click(screen.getByLabelText('I verified the identity for Synthetic Player'))
    expect(screen.getByRole('button', { name: 'Approve request' })).toBeEnabled()
    current = { ...management, requests: [{ ...management.requests[0], profileName: 'Renamed Player', profileVersion: 2 }] }
    await user.click(screen.getByRole('button', { name: 'Refresh invitations' }))
    const confirmation = await screen.findByLabelText('I verified the identity for Renamed Player')
    expect(confirmation).not.toBeChecked()
    expect(screen.getByText('Claim profile: Renamed Player (profile-id, version 2)')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Approve request' })).toBeDisabled()
  })

  it('guides expired proof recovery without asking for secrets', () => {
    show(<InvitationAcceptanceForm session={session()} />)
    expect(screen.getByText(/ask the manager to revoke the original/i)).toHaveTextContent(
      'Give them the invitation ID from the captured invitation message, not either secret.',
    )
  })

  it('reports disabled local delivery without exposing invitation creation controls', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(json({}, 503)))
    show(<InvitationManager session={session()} groupId="group-id" profiles={[]} isOwner
      settingsVersion={1} onPolicyUpdated={vi.fn()} />)
    expect(await screen.findByText(/Local invitation capture is disabled/)).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Create local invitation' })).not.toBeInTheDocument()
    expect(screen.queryByText(/queued for local capture/)).not.toBeInTheDocument()
  })
})
