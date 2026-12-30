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
import { ClaimManager, ClaimProfile } from './ProfileClaims'
import { OwnershipTransfers } from './OwnershipTransfers'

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

describe('profile claims', () => {
  it('submits email proof only for the current challenge and does not reveal matching profiles', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(json({ requestId: 'claim-1' }))
      .mockResolvedValueOnce(json(false))
      .mockResolvedValueOnce(json(true))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<ClaimProfile session={session()} />)
    await user.click(screen.getByRole('button', { name: 'Claim a profile' }))
    await user.click(screen.getByLabelText(/^Group claim code/))
    await user.paste('synthetic-code')
    await user.click(screen.getByLabelText(/^Profile email or mobile/))
    await user.paste('test@example.invalid')
    await user.click(screen.getByRole('button', { name: 'Get verification code' }))
    expect(JSON.parse(fetchMock.mock.calls[0][1].body)).toEqual({ code: 'synthetic-code', contact: 'test@example.invalid' })
    const proof = await screen.findByLabelText(/^Claim proof token/)
    await user.click(proof)
    await user.paste('bad-proof')
    await user.click(screen.getByRole('button', { name: 'Verify and request access' }))
    expect(await screen.findByText(/Proof invalid or expired/)).toBeVisible()
    expect(proof).toHaveValue('')
    await user.click(proof)
    await user.paste('synthetic-proof')
    await user.click(screen.getByRole('button', { name: 'Verify and request access' }))
    expect(await screen.findByText(/If a profile matches/)).toBeVisible()
    expect(JSON.parse(fetchMock.mock.calls[2][1].body)).toEqual({ requestId: 'claim-1', token: 'synthetic-proof' })
    expect(screen.queryByLabelText(/^Claim proof token/)).not.toBeInTheDocument()
  })

  describe('ownership transfers', () => {
    it('requires explicit recipient confirmation before accepting', async () => {
      const fetchMock = vi.fn(async (_path: string, init?: RequestInit) => {
        if (init?.method === 'POST') return new Response(null, { status: 204 })
        return json({ currentAccountId: 'synthetic-applicant', candidates: [], requests: [{
          id: 'transfer', recipientAccountId: 'synthetic-applicant', initiatorAccountId: 'owner',
          previousOwnerAccountId: 'owner', expiresAt: '2027-01-03T00:00:00Z',
        }] })
      })
      vi.stubGlobal('fetch', fetchMock)
      const onAccepted = vi.fn()
      const user = userEvent.setup()
      show(<OwnershipTransfers session={session()} groupId="group" isOwner={false} onAccepted={onAccepted} />)
      await user.click(screen.getByRole('button', { name: 'Manage ownership transfers' }))
      const accept = await screen.findByRole('button', { name: 'Accept ownership' })
      expect(accept).toBeDisabled()
      await user.click(screen.getByLabelText('I accept ownership of this group'))
      await user.click(accept)
      await waitFor(() => expect(onAccepted).toHaveBeenCalledOnce())
      const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')
      expect(JSON.parse(String(call?.[1]?.body))).toEqual({ accept: true })
    })

    it('clears stale requests after a decision conflict', async () => {
      vi.stubGlobal('fetch', vi.fn(async (_path: string, init?: RequestInit) => {
        if (init?.method === 'POST') return json({}, 409)
        return json({ currentAccountId: 'synthetic-applicant', candidates: [], requests: [{
          id: 'transfer', recipientAccountId: 'synthetic-applicant', initiatorAccountId: 'owner',
          previousOwnerAccountId: 'owner', expiresAt: '2027-01-03T00:00:00Z',
        }] })
      }))
      const user = userEvent.setup()
      show(<OwnershipTransfers session={session()} groupId="group" isOwner={false} onAccepted={vi.fn()} />)
      await user.click(screen.getByRole('button', { name: 'Manage ownership transfers' }))
      await user.click(await screen.findByLabelText('I accept ownership of this group'))
      await user.click(screen.getByRole('button', { name: 'Accept ownership' }))
      expect(await screen.findByText(/transfer is no longer current/i)).toBeVisible()
      expect(screen.queryByRole('button', { name: 'Accept ownership' })).not.toBeInTheDocument()
    })
  })

  it('requires an explicit candidate and fresh confirmation after selection changes', async () => {
    const candidates = ['a', 'b'].map((profileId, index) => ({ profileId, displayName: 'Same name', version: 1 + index }))
    const pending = { requestId: 'claim-2', accountId: 'account', candidates, expiresAt: '2027-01-01T00:00:00Z' }
    const fetchMock = vi.fn(async (path: string, init?: RequestInit) => {
      if (path.endsWith('/profiles')) return json([])
      if (init?.method === 'POST') return json({}, 409)
      return json({ code: 'synthetic', requests: [pending] })
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<ClaimManager session={session()} groupId="group" profiles={[]} onRefresh={vi.fn()} />)
    await user.click(screen.getByRole('button', { name: 'Manage profile claims' }))
    const approve = await screen.findByRole('button', { name: 'Approve profile claim' })
    const confirmation = screen.getByLabelText(/I confirmed the applicant/)
    expect(approve).toBeDisabled()
    expect(confirmation).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Replace group code' })).toBeDisabled()
    for (const name of ['Same name (a)', 'Same name (b)']) {
      await user.click(screen.getByLabelText('Matching profile'))
      await user.click(screen.getByRole('option', { name }))
      expect(confirmation).not.toBeChecked()
      expect(approve).toBeDisabled()
      await user.click(confirmation)
    }
    await user.click(approve)
    const call = fetchMock.mock.calls.find(([path]) => path.endsWith('/claims/requests/claim-2/decision'))!
    expect(JSON.parse(String(call[1]?.body))).toEqual({
      approve: true, profileId: 'b', profileVersion: 2, confirmIdentity: true,
    })
    expect(await screen.findByText(/claim or profile changed/)).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Approve profile claim' })).not.toBeInTheDocument()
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

  it('does not let organizers decide legacy profile claims', async () => {
    const fetchMock = vi.fn(async (_path: string, init?: RequestInit) =>
      init?.method === 'POST'
        ? json({ requestId: 'claim-id', state: 'Accepted' })
        : json(management))
    vi.stubGlobal('fetch', fetchMock)
    show(<InvitationManager session={session()} groupId="group-id" profiles={[]} isOwner={false}
      settingsVersion={1} onPolicyUpdated={vi.fn()} />)
    const approve = await screen.findByRole('button', { name: 'Approve request' })
    expect(approve).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Reject request' })).toBeDisabled()
    expect(screen.queryByLabelText('Require approval for email membership')).not.toBeInTheDocument()
    expect(screen.getByText(/Invitations grant membership only/)).toBeVisible()
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false)
  })

  it('lets owners reject pending legacy claims while retaining membership-only invitations', async () => {
    const fetchMock = vi.fn(async (_path: string, init?: RequestInit) =>
      init?.method === 'POST' ? json({ requestId: 'claim-id', state: 'Rejected' }) : json(management))
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    show(<InvitationManager session={session()} groupId="group-id" isOwner settingsVersion={1}
      onPolicyUpdated={vi.fn()} profiles={[
        { id: 'profile-id', displayName: 'Synthetic Player', isAccountless: true, version: 1 },
        { id: 'second-profile', displayName: 'Synthetic Player', isAccountless: true, version: 1 },
      ]} />)
    expect(await screen.findByText('Claim profile: Synthetic Player (profile-id, version 1)')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Approve request' })).toBeDisabled()
    expect(screen.queryByLabelText('Optional profile claim')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Reject request' }))
    await waitFor(() => expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(true))
    const call = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(JSON.parse(String(call[1]?.body))).toEqual({
      approve: false, identityVerified: false, profileId: null, profileVersion: null,
    })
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
