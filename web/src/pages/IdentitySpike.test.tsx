import { StrictMode } from 'react'
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { readAuthConfig } from '../auth/authConfig'
import { getAuthSession, type AuthSession } from '../auth/authClient'
import App from '../App'
import { theme } from '../theme'

const msalClient = vi.hoisted(() => ({
  initialize: vi.fn(),
  handleRedirectPromise: vi.fn(),
  getAllAccounts: vi.fn(),
  getActiveAccount: vi.fn(),
  setActiveAccount: vi.fn(),
  loginRedirect: vi.fn(),
  logoutRedirect: vi.fn(),
  addEventCallback: vi.fn(),
}))

vi.mock('@azure/msal-browser', async (importOriginal) => ({
  ...await importOriginal<typeof import('@azure/msal-browser')>(),
  PublicClientApplication: vi.fn(function () { return msalClient }),
}))

vi.mock('../auth/authConfig', () => ({ readAuthConfig: vi.fn() }))
vi.mock('../auth/authClient', async (importOriginal) => ({
  ...await importOriginal<typeof import('../auth/authClient')>(),
  getAuthSession: vi.fn(),
}))

const session = {
  signedIn: false,
  receivedRedirect: false,
  syncing: false,
  signIn: vi.fn(),
  signOut: vi.fn(),
  getAccessToken: vi.fn(),
  subscribe: vi.fn(() => () => {}),
}

beforeEach(() => {
  vi.clearAllMocks()
  session.signIn.mockResolvedValue(undefined)
  session.signOut.mockResolvedValue(undefined)
  msalClient.addEventCallback.mockReturnValue('callback')
  vi.mocked(readAuthConfig).mockReturnValue({
    valid: true,
    config: {
      clientId: '11111111-2222-3333-4444-555555555555',
      tenantId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
      authority: 'https://exampletest.ciamlogin.com/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
      redirectUri: 'http://localhost:5173/auth/callback',
    },
  })
  vi.mocked(getAuthSession).mockResolvedValue(session)
})

afterEach(() => window.history.replaceState(null, '', '/'))

function renderSpike(path = '/sign-in') {
  return render(
    <StrictMode>
      <ThemeProvider theme={theme}>
        <MemoryRouter initialEntries={[path]}><App /></MemoryRouter>
      </ThemeProvider>
    </StrictMode>,
  )
}

describe('identity spike routes', () => {
  it('describes tenant-dependent sign-in options and the remaining limitations', async () => {
    renderSpike()
    expect(await screen.findByRole('heading', { name: 'Test identity sign-in' })).toBeVisible()
    expect(screen.getByText(/depending on the customer tenant configuration/i)).toHaveTextContent(
      'email one-time passcode, Google or personal Microsoft accounts',
    )
    expect(screen.getByText(/account linking and recovery are not implemented/i)).toBeVisible()
    expect(screen.getByText(/grants no group membership/)).toBeVisible()
  })

  it('blocks sign-in with actionable setup feedback when configuration is absent', async () => {
    vi.mocked(readAuthConfig).mockReturnValue({ valid: false, message: 'Configure local tenant details.' })
    renderSpike()
    expect(await screen.findByText('Configure local tenant details.')).toBeVisible()
    expect(screen.queryByRole('button', { name: 'Continue to Entra sign-in' })).not.toBeInTheDocument()
    expect(getAuthSession).not.toHaveBeenCalled()
  })

  it('starts sign-in only on user action and allows retry after a redacted failure', async () => {
    session.signIn.mockRejectedValueOnce(new Error('synthetic-private-provider-response'))
    const user = userEvent.setup()
    renderSpike()
    const button = await screen.findByRole('button', { name: 'Continue to Entra sign-in' })
    expect(session.signIn).not.toHaveBeenCalled()
    await user.click(button)
    expect(await screen.findByText('Identity operation failed')).toBeVisible()
    expect(screen.queryByText(/synthetic-private-provider-response/)).not.toBeInTheDocument()
    expect(button).toBeEnabled()
    await user.click(button)
    expect(session.signIn).toHaveBeenCalledTimes(2)
    expect(button).toBeDisabled()
  })

  it('shows no account details and uses the SDK sign-out operation', async () => {
    vi.mocked(getAuthSession).mockResolvedValue({ ...session, signedIn: true, receivedRedirect: true })
    const user = userEvent.setup()
    renderSpike('/auth/callback')
    await user.click(await screen.findByRole('button', { name: 'Sign out of Entra' }))
    expect(session.signOut).toHaveBeenCalledTimes(1)
    expect(screen.getByText(/not server authorization/)).toBeVisible()
    expect(screen.queryByRole('combobox', { name: 'Current group' })).not.toBeInTheDocument()
  })

  it('does not promote a bare callback to success and removes callback data from history', async () => {
    window.history.replaceState(null, '', '/auth/callback?code=synthetic-code#state=synthetic-state')
    renderSpike('/auth/callback')
    expect(await screen.findByText(/No completed sign-in response is available/)).toBeVisible()
    await waitFor(() => expect(window.location.search + window.location.hash).toBe(''))
    expect(session.signIn).not.toHaveBeenCalled()
    expect(screen.queryByText('Browser identity session available')).not.toBeInTheDocument()
  })

  it('does not keep reporting a signed-in session after a sign-out failure', async () => {
    vi.mocked(getAuthSession).mockResolvedValue({ ...session, signedIn: true })
    session.signOut.mockRejectedValue(new Error('synthetic-private-logout-response'))
    const user = userEvent.setup()
    renderSpike()
    await user.click(await screen.findByRole('button', { name: 'Sign out of Entra' }))
    expect(await screen.findByText('Identity setup or callback failed')).toBeVisible()
    expect(screen.queryByText('Browser identity session available')).not.toBeInTheDocument()
    expect(screen.queryByText(/synthetic-private-logout-response/)).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Reload identity setup' })).toHaveAttribute('href', '/sign-in')
  })

  it('updates the visible session when another tab signs out', async () => {
    let update: (() => void) | undefined
    const shared = {
      ...session,
      signedIn: true,
      subscribe: (listener: () => void) => {
        update = listener
        return () => { update = undefined }
      },
    }
    vi.mocked(getAuthSession).mockResolvedValue(shared)
    renderSpike()
    expect(await screen.findByText('Browser identity session available')).toBeVisible()
    shared.signedIn = false
    act(() => update?.())
    expect(screen.getByText('Not signed in')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Continue to Entra sign-in' })).toBeVisible()
  })

  it('invalidates a failed logout across SPA navigation without processing the redirect again', async () => {
    const account = {
      homeAccountId: 'synthetic-home',
      environment: 'exampletest.ciamlogin.com',
      tenantId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
      username: 'test@example.invalid',
      localAccountId: 'synthetic-local',
    }
    msalClient.initialize.mockResolvedValue(undefined)
    msalClient.handleRedirectPromise.mockResolvedValue({ account })
    msalClient.getAllAccounts.mockReturnValue([account])
    msalClient.getActiveAccount.mockReturnValue(account)
    msalClient.logoutRedirect.mockImplementation(async () => {
      msalClient.getAllAccounts.mockReturnValue([])
      msalClient.getActiveAccount.mockReturnValue(null)
      throw new Error('synthetic-private-logout-response')
    })
    const actual = await vi.importActual<typeof import('../auth/authClient')>('../auth/authClient')
    vi.mocked(getAuthSession).mockImplementation(actual.getAuthSession)
    const user = userEvent.setup()
    renderSpike()
    await user.click(await screen.findByRole('button', { name: 'Sign out of Entra' }))
    expect(await screen.findByText('Identity setup or callback failed')).toBeVisible()
    await user.click(screen.getByRole('link', { name: 'Return to synthetic prototype' }))
    expect(screen.queryByText('Identity validation spike')).not.toBeInTheDocument()
    await user.click(screen.getAllByRole('link', { name: 'Identity spike' })[0])
    expect(await screen.findByText('Identity setup or callback failed')).toBeVisible()
    expect(screen.queryByText('Browser identity session available')).not.toBeInTheDocument()
    expect(screen.queryByText(/synthetic-private-logout-response/)).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Reload identity setup' })).toHaveAttribute('href', '/sign-in')
    expect(msalClient.initialize).toHaveBeenCalledTimes(1)
    expect(msalClient.handleRedirectPromise).toHaveBeenCalledTimes(1)
  })

  it('surfaces callback rejection without displaying raw provider data', async () => {
    vi.mocked(getAuthSession).mockRejectedValue(new Error('synthetic-private-token'))
    window.history.replaceState(null, '', '/auth/callback?code=synthetic-code#state=synthetic-state')
    renderSpike('/auth/callback')
    expect(await screen.findByText('Identity setup or callback failed')).toBeVisible()
    await waitFor(() => expect(window.location.search + window.location.hash).toBe(''))
    expect(screen.queryByText(/synthetic-private-token/)).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sign out of Entra' })).not.toBeInTheDocument()
  })

  it('does not rewrite a different route when callback processing finishes after unmount', async () => {
    const complete = vi.fn<(value: AuthSession) => void>()
    const pending = new Promise<AuthSession>((resolve) => complete.mockImplementation(resolve))
    vi.mocked(getAuthSession).mockReturnValue(pending)
    window.history.replaceState(null, '', '/auth/callback?code=synthetic-code')
    const { unmount } = renderSpike('/auth/callback')
    await waitFor(() => expect(getAuthSession).toHaveBeenCalled())
    unmount()
    window.history.replaceState(null, '', '/')
    await act(async () => { complete(session); await pending })
    expect(window.location.pathname).toBe('/')
  })
})
