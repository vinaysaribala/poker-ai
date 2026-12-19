import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthError, PublicClientApplication, type AccountInfo } from '@azure/msal-browser'
import type { AuthConfig } from './authConfig'

const client = vi.hoisted(() => ({
  initialize: vi.fn(),
  handleRedirectPromise: vi.fn(),
  getAllAccounts: vi.fn(),
  getActiveAccount: vi.fn(),
  setActiveAccount: vi.fn(),
  loginRedirect: vi.fn(),
  logoutRedirect: vi.fn(),
}))

vi.mock('@azure/msal-browser', async (importOriginal) => ({
  ...await importOriginal<typeof import('@azure/msal-browser')>(),
  PublicClientApplication: vi.fn(function () { return client }),
}))

const config: AuthConfig = {
  clientId: '11111111-2222-3333-4444-555555555555',
  tenantId: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
  authority: 'https://exampletest.ciamlogin.com/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
  redirectUri: 'http://localhost:5173/auth/callback',
}
const account: AccountInfo = {
  homeAccountId: 'synthetic-home',
  environment: 'exampletest.ciamlogin.com',
  tenantId: config.tenantId,
  username: 'test@example.invalid',
  localAccountId: 'synthetic-local',
}

beforeEach(() => {
  vi.resetModules()
  vi.clearAllMocks()
  client.initialize.mockResolvedValue(undefined)
  client.handleRedirectPromise.mockResolvedValue(null)
  client.getAllAccounts.mockReturnValue([])
  client.getActiveAccount.mockReturnValue(null)
  client.loginRedirect.mockResolvedValue(undefined)
  client.logoutRedirect.mockResolvedValue(undefined)
})

describe('MSAL identity session', () => {
  it('processes the redirect once across StrictMode consumers without starting login', async () => {
    const { getAuthSession } = await import('./authClient')
    const first = getAuthSession(config)
    expect(getAuthSession(config)).toBe(first)
    await expect(first).resolves.toMatchObject({ signedIn: false, receivedRedirect: false })
    expect(client.initialize).toHaveBeenCalledTimes(1)
    expect(client.handleRedirectPromise).toHaveBeenCalledExactlyOnceWith({
      navigateToLoginRequestUrl: false,
    })
    expect(client.loginRedirect).not.toHaveBeenCalled()
    expect(PublicClientApplication).toHaveBeenCalledWith(expect.objectContaining({
      auth: expect.objectContaining({
        authority: config.authority,
        knownAuthorities: ['exampletest.ciamlogin.com'],
        redirectUri: config.redirectUri,
      }),
      cache: { cacheLocation: 'sessionStorage' },
      system: expect.objectContaining({ allowPlatformBroker: false }),
    }))
  })

  it('uses the SDK response for sign-in and the same account for sign-out', async () => {
    client.handleRedirectPromise.mockResolvedValue({ account })
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    expect(session).toMatchObject({ signedIn: true, receivedRedirect: true })
    expect(client.setActiveAccount).toHaveBeenCalledWith(account)
    await session.signIn()
    expect(client.loginRedirect).toHaveBeenCalledWith({
      scopes: ['openid', 'profile'],
      prompt: 'select_account',
      redirectUri: config.redirectUri,
    })
    await session.signOut()
    expect(client.logoutRedirect).toHaveBeenCalledWith({
      account,
      postLogoutRedirectUri: config.redirectUri,
    })
  })

  it.each(['state_mismatch', 'nonce_mismatch', 'invalid_grant', 'access_denied'])(
    'does not turn a rejected %s response into a cached-account success',
    async (errorCode) => {
      client.getAllAccounts.mockReturnValue([account])
      client.handleRedirectPromise.mockRejectedValue(new AuthError(errorCode, 'Synthetic rejection'))
      const { getAuthSession } = await import('./authClient')
      await expect(getAuthSession(config)).rejects.toMatchObject({ errorCode })
      expect(client.setActiveAccount).not.toHaveBeenCalled()
    },
  )

  it('rejects a response from another tenant', async () => {
    client.handleRedirectPromise.mockResolvedValue({
      account: { ...account, tenantId: '00000000-0000-0000-0000-000000000000' },
    })
    const { getAuthSession } = await import('./authClient')
    await expect(getAuthSession(config)).rejects.toThrow('Unexpected identity tenant.')
  })

  it('rejects a redirect without an account rather than reusing an older cached identity', async () => {
    client.handleRedirectPromise.mockResolvedValue({ account: null })
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    await expect(getAuthSession(config)).rejects.toThrow('Missing identity account')
    expect(client.setActiveAccount).not.toHaveBeenCalled()
  })

  it('does not silently choose between multiple cached accounts', async () => {
    client.getAllAccounts.mockReturnValue([account, { ...account, homeAccountId: 'other' }])
    const { getAuthSession } = await import('./authClient')
    await expect(getAuthSession(config)).rejects.toThrow('Ambiguous cached identity.')
  })

  it('provides actionable errors without echoing provider messages or tokens', async () => {
    const { authFailureMessage } = await import('./authClient')
    const error = new AuthError('access_denied', 'synthetic-sensitive-provider-message')
    expect(authFailureMessage(error)).toContain('cancelled or denied')
    expect(authFailureMessage(error)).not.toContain('synthetic-sensitive-provider-message')
    expect(authFailureMessage(new Error('synthetic-token'))).not.toContain('synthetic-token')
  })
})
