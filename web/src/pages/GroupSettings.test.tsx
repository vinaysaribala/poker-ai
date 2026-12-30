import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthSession } from '../auth/authClient'
import { getAuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { theme } from '../theme'
import { GroupSettingsPage } from './GroupSettings'
import { connectRealtime } from '../realtime/realtimeClient'

vi.mock('../auth/authClient', () => ({ getAuthSession: vi.fn() }))
vi.mock('../auth/authConfig', () => ({ readAuthConfig: vi.fn() }))
vi.mock('../realtime/realtimeClient', () => ({ connectRealtime: vi.fn() }))

let revokeAccess: (() => void | Promise<void>) | undefined
let refreshGroup: (() => Promise<void>) | undefined

const session: AuthSession = {
  signedIn: true,
  syncing: false,
  receivedRedirect: false,
  signIn: vi.fn(),
  signOut: vi.fn(),
  getAccessToken: vi.fn(),
  subscribe: listener => { listener(); return () => {} },
}

const initialGroup = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'Synthetic group',
  currencyCode: 'USD',
  timeZoneId: 'UTC',
  defaultBuyInAmount: 10,
  defaultPointsPerBuyIn: 200,
  playerEntryMode: 'OrganizerOnly',
  isArchived: false,
  settingsVersion: 1,
}

function renderPage() {
  return render(<ThemeProvider theme={theme}><MemoryRouter><GroupSettingsPage /></MemoryRouter></ThemeProvider>)
}

function jsonResponse(data: unknown, status = 200) {
  return new Response(JSON.stringify(data), { status, headers: { 'Content-Type': 'application/json' } })
}

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(readAuthConfig).mockReturnValue({
    valid: true,
    config: {
      clientId: 'synthetic', tenantId: 'synthetic', authority: 'https://example.invalid',
      redirectUri: 'http://localhost:5173/auth/callback', apiScope: 'api://synthetic/access',
    },
  })
  vi.mocked(getAuthSession).mockResolvedValue(session)
  vi.mocked(session.getAccessToken).mockResolvedValue('synthetic-token')
  revokeAccess = undefined
  refreshGroup = undefined
  vi.mocked(connectRealtime).mockImplementation(async (_session, _groupId, _getGame, refresh, revoked) => {
    revokeAccess = revoked
    refreshGroup = refresh
    await refresh()
    return { setGame: vi.fn(), stop: vi.fn() }
  })
})

describe('group settings', () => {
  it('preserves a draft and its original version when live settings change', async () => {
    let group = { ...initialGroup }
    const fetchMock = vi.fn(async (path: string, init?: RequestInit) => {
      if (path.endsWith('/access')) return jsonResponse({ role: 'Organizer', allowedOperations: ['ChangeGroupSettings'] })
      if (path.endsWith('/profiles')) return jsonResponse([])
      if (path.endsWith('/groups/')) return jsonResponse([initialGroup])
      if (init?.method === 'PUT') return jsonResponse({}, 409)
      return jsonResponse(group)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage()
    const name = await screen.findByLabelText(/^Name/)
    await user.clear(name)
    await user.type(name, 'Unsaved draft')
    group = { ...group, name: 'Updated elsewhere', settingsVersion: 2 }
    await act(async () => { await refreshGroup?.() })
    expect(name).toHaveValue('Unsaved draft')
    expect(screen.getByText(/settings changed elsewhere/i)).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Save settings' }))
    const update = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(JSON.parse(String(update?.[1]?.body)).expectedVersion).toBe(1)
  })

  it('clears protected group controls when live access is revoked', async () => {
    vi.stubGlobal('fetch', vi.fn(async (path: string) => {
      if (path.endsWith('/access')) return jsonResponse({ role: 'Owner', allowedOperations: ['ManageMembers', 'ChangeGroupSettings'] })
      if (path.endsWith('/profiles')) return jsonResponse([{ id: 'profile', displayName: 'Synthetic player', isAccountless: true, version: 1 }])
      if (path.endsWith('/groups/')) return jsonResponse([initialGroup])
      if (path.endsWith('/invitations')) return jsonResponse({ requireEmailApproval: false, invitations: [], requests: [] })
      return jsonResponse(initialGroup)
    }))
    renderPage()
    await screen.findByText('Synthetic player')
    await act(async () => { await revokeAccess?.() })
    expect(screen.queryByText('Synthetic player')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save settings' })).not.toBeInTheDocument()
    expect(screen.getByText(/group access changed or live updates were interrupted/i)).toBeVisible()
  })

  it('requires a new amount after a currency change and sends the current version', async () => {
    const legacyGroup = { ...initialGroup, playerEntryMode: 'Direct' }
    const fetchMock = vi.fn(async (path: string, init?: RequestInit) => {
      if (init?.method === 'PUT') return jsonResponse({ ...initialGroup, currencyCode: 'INR', defaultBuyInAmount: 500, settingsVersion: 2 })
      if (path.endsWith('/access')) return jsonResponse({ role: 'Organizer', allowedOperations: ['ChangeGroupSettings'] })
      if (path.endsWith('/profiles')) return jsonResponse([])
      if (path.endsWith('/groups/')) return jsonResponse([legacyGroup])
      return jsonResponse(legacyGroup)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage()
    await screen.findByRole('heading', { name: 'Group settings' })
    expect(screen.queryByLabelText('Player entry mode')).not.toBeInTheDocument()
    expect(screen.getByText('Players have read-only access to games they participate in.')).toBeVisible()
    await user.click(screen.getByLabelText('Currency'))
    await user.click(screen.getByRole('option', { name: 'INR' }))
    const amount = screen.getByLabelText(/Default buy-in amount/)
    expect(amount).toHaveValue('')
    await user.type(amount, '500')
    await user.click(screen.getByRole('button', { name: 'Save settings' }))
    await waitFor(() => {
      const update = fetchMock.mock.calls.find(([, init]) => init?.method === 'PUT')
      expect(update).toBeDefined()
      expect(JSON.parse(String(update?.[1]?.body))).toMatchObject({
        currencyCode: 'INR', defaultBuyInAmount: 500, playerEntryMode: 'OrganizerOnly', expectedVersion: 1,
      })
    })
  })

  it('shows a player the server defaults without edit controls or other profiles', async () => {
    const fetchMock = vi.fn(async (path: string) => {
      if (path.endsWith('/access')) return jsonResponse({ role: 'Player', allowedOperations: [] })
      if (path.endsWith('/groups/')) return jsonResponse([initialGroup])
      return jsonResponse(initialGroup)
    })
    vi.stubGlobal('fetch', fetchMock)
    renderPage()
    await screen.findByRole('heading', { name: 'Group settings' })
    expect(screen.getByLabelText(/Default buy-in amount/)).toHaveValue('10')
    expect(screen.getByRole('button', { name: 'Create group' })).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Save settings' })).not.toBeInTheDocument()
    expect(fetchMock.mock.calls.some(([path]) => path.endsWith('/profiles'))).toBe(false)
  })

  it('preserves unsaved settings and uses the updated version after a policy change', async () => {
    let group = { ...initialGroup }
    let policy = false
    const fetchMock = vi.fn(async (path: string, init?: RequestInit) => {
      if (path.endsWith('/access')) return jsonResponse({ role: 'Owner', allowedOperations: ['ManageMembers', 'ChangeGroupSettings'] })
      if (path.endsWith('/profiles')) return jsonResponse([])
      if (path.endsWith('/groups/')) return jsonResponse([group])
      if (path.endsWith('/invitations/policy')) {
        const body = JSON.parse(String(init?.body))
        if (body.expectedVersion !== group.settingsVersion) return jsonResponse({}, 409)
        policy = body.requireEmailApproval
        group = { ...group, settingsVersion: group.settingsVersion + 1 }
        return jsonResponse({ settingsVersion: group.settingsVersion })
      }
      if (path.endsWith('/invitations')) return jsonResponse({ requireEmailApproval: policy, invitations: [], requests: [] })
      if (init?.method === 'PUT') {
        const body = JSON.parse(String(init.body))
        if (body.expectedVersion !== group.settingsVersion) return jsonResponse({}, 409)
        group = { ...group, ...body, settingsVersion: group.settingsVersion + 1 }
        return jsonResponse(group)
      }
      return jsonResponse(group)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage()
    const name = await screen.findByLabelText(/^Name/)
    await user.clear(name)
    await user.type(name, 'Unsaved synthetic name')
    await user.click(await screen.findByLabelText('Require approval for email membership'))
    await waitFor(() => expect(screen.getByLabelText('Require approval for email membership')).toBeChecked())
    expect(name).toHaveValue('Unsaved synthetic name')
    await user.click(screen.getByRole('button', { name: 'Save settings' }))
    expect(await screen.findByText('Group settings saved.')).toBeVisible()
    const update = fetchMock.mock.calls.find(([path, init]) => path.endsWith(initialGroup.id) && init?.method === 'PUT')
    expect(JSON.parse(String(update?.[1]?.body))).toMatchObject({ name: 'Unsaved synthetic name', expectedVersion: 2 })
  })

  it('does not silently overwrite an independently changed group when policy update conflicts', async () => {
    const fetchMock = vi.fn(async (path: string) => {
      if (path.endsWith('/access')) return jsonResponse({ role: 'Owner', allowedOperations: ['ManageMembers', 'ChangeGroupSettings'] })
      if (path.endsWith('/profiles')) return jsonResponse([])
      if (path.endsWith('/groups/')) return jsonResponse([initialGroup])
      if (path.endsWith('/invitations/policy')) return jsonResponse({}, 409)
      if (path.endsWith('/invitations')) return jsonResponse({ requireEmailApproval: false, invitations: [], requests: [] })
      return jsonResponse(initialGroup)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderPage()
    const name = await screen.findByLabelText(/^Name/)
    await user.clear(name)
    await user.type(name, 'Unsaved draft')
    await user.click(await screen.findByLabelText('Require approval for email membership'))
    expect(await screen.findByText(/invitation, profile, or group settings changed/i)).toBeVisible()
    expect(name).toHaveValue('Unsaved draft')
    expect(screen.getByLabelText('Require approval for email membership')).not.toBeChecked()
  })
})
