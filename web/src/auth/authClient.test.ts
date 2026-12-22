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
  acquireTokenSilent: vi.fn(),
  addEventCallback: vi.fn(),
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

let channels: TestChannel[] = []
let callbacks: Array<(event: { eventType: string; correlationId: string }) => void> = []

class TestChannel extends EventTarget {
  readonly name: string

  constructor(name: string) {
    super()
    this.name = name
    channels.push(this)
  }

  postMessage(data: unknown) {
    for (const channel of channels) {
      if (channel !== this && channel.name === this.name) {
        channel.dispatchEvent(new MessageEvent('message', { data }))
      }
    }
  }

  close() {
    channels = channels.filter((channel) => channel !== this)
  }
}

beforeEach(() => {
  vi.resetModules()
  vi.clearAllMocks()
  channels = []
  callbacks = []
  vi.stubGlobal('BroadcastChannel', TestChannel)
  client.addEventCallback.mockImplementation((callback: (event: { eventType: string; correlationId: string }) => void) => {
    callbacks.push(callback)
    return 'callback'
  })
  client.initialize.mockResolvedValue(undefined)
  client.handleRedirectPromise.mockResolvedValue(null)
  client.getAllAccounts.mockReturnValue([])
  client.getActiveAccount.mockReturnValue(null)
  client.loginRedirect.mockResolvedValue(undefined)
  client.logoutRedirect.mockResolvedValue(undefined)
})

describe('MSAL identity session', () => {
  it('obtains an API token only for the current signed-in account and configured scope', async () => {
    client.getAllAccounts.mockReturnValue([account])
    client.acquireTokenSilent.mockResolvedValue({ account, accessToken: 'synthetic-access-token' })
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession({ ...config, apiScope: 'api://synthetic/access' })
    await expect(session.getAccessToken()).resolves.toBe('synthetic-access-token')
    expect(client.acquireTokenSilent).toHaveBeenCalledWith({
      account, scopes: ['api://synthetic/access'],
    })
    client.acquireTokenSilent.mockResolvedValue({ account: { ...account, localAccountId: 'other' }, accessToken: 'synthetic' })
    await expect(session.getAccessToken()).rejects.toThrow('identity session changed')
    expect(session.signedIn).toBe(false)
  })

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
      cache: { cacheLocation: 'localStorage' },
      system: expect.objectContaining({ allowPlatformBroker: false }),
    }))
  })

  it('uses the SDK response for sign-in and the same account for sign-out', async () => {
    client.handleRedirectPromise.mockResolvedValue({ account })
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    expect(session).toMatchObject({ signedIn: true, receivedRedirect: true })
    expect(client.setActiveAccount).toHaveBeenCalledWith(account)
    await session.signOut()
    expect(client.logoutRedirect).toHaveBeenCalledWith({
      account,
      correlationId: expect.any(String),
      postLogoutRedirectUri: config.redirectUri,
    })
  })

  it('starts sign-in only when there is no shared account', async () => {
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    await session.signIn()
    expect(client.loginRedirect).toHaveBeenCalledWith({
      scopes: ['openid', 'profile'],
      prompt: 'select_account',
      redirectUri: config.redirectUri,
    })
    client.getAllAccounts.mockReturnValue([account])
    await expect(session.signIn()).rejects.toThrow('Sign out before switching accounts.')
    expect(client.loginRedirect).toHaveBeenCalledTimes(1)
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
    const otherTenant = { ...account, tenantId: '00000000-0000-0000-0000-000000000000' }
    client.handleRedirectPromise.mockResolvedValue({ account: otherTenant })
    client.getAllAccounts.mockReturnValue([otherTenant])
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
    client.getActiveAccount.mockReturnValue(account)
    await expect(getAuthSession(config)).rejects.toThrow('Multiple local test accounts')
  })

  it('updates another tab on sign-in and sign-out without repeating its redirect', async () => {
    const first = await import('./authClient')
    const firstSession = await first.getAuthSession(config)
    const changed = vi.fn()
    firstSession.subscribe(changed)

    client.getAllAccounts.mockReturnValue([account])
    client.handleRedirectPromise.mockResolvedValue({ account })
    vi.resetModules()
    const second = await import('./authClient')
    const secondSession = await second.getAuthSession(config)
    expect(firstSession.signedIn).toBe(true)
    expect(secondSession.signedIn).toBe(true)
    expect(changed).toHaveBeenCalled()

    client.logoutRedirect.mockImplementation(async (request: { correlationId: string }) => {
      expect(firstSession.syncing).toBe(true)
      expect(firstSession.signedIn).toBe(false)
      client.getAllAccounts.mockReturnValue([])
      for (const callback of callbacks) {
        callback({ eventType: 'msal:logoutSuccess', correlationId: request.correlationId })
      }
    })
    await secondSession.signOut()
    expect(firstSession.syncing).toBe(false)
    expect(firstSession.signedIn).toBe(false)
    expect(secondSession.signedIn).toBe(false)
    expect(client.handleRedirectPromise).toHaveBeenCalledTimes(2)
    expect(await first.getAuthSession(config)).toBe(firstSession)
  })

  it('invalidates other tabs when sign-out fails', async () => {
    client.getAllAccounts.mockReturnValue([account])
    const first = await import('./authClient')
    const firstSession = await first.getAuthSession(config)
    const changed = vi.fn()
    firstSession.subscribe(changed)
    vi.resetModules()
    const second = await import('./authClient')
    const secondSession = await second.getAuthSession(config)
    client.logoutRedirect.mockRejectedValue(new Error('synthetic logout failure'))

    await expect(secondSession.signOut()).rejects.toThrow('synthetic logout failure')
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({
      message: 'Sign-out failed in another tab. Reload identity setup.',
    }))
    await expect(first.getAuthSession(config)).rejects.toThrow('Identity session invalidated')
  })

  it('does not restore a session when a delayed sign-in overlaps an unfinished logout', async () => {
    vi.useFakeTimers()
    try {
      client.getAllAccounts.mockReturnValue([account])
      const { getAuthSession } = await import('./authClient')
      const session = await getAuthSession(config)
      const changed = vi.fn()
      session.subscribe(changed)
      const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
      const peerMessage = vi.fn()
      sender.addEventListener('message', peerMessage)

      sender.postMessage('sign-out-start')
      expect(session.signedIn).toBe(false)
      expect(session.syncing).toBe(true)
      sender.postMessage({
        type: 'sign-in',
        homeAccountId: account.homeAccountId,
        localAccountId: account.localAccountId,
      })
      client.getAllAccounts.mockReturnValue([])
      await vi.advanceTimersByTimeAsync(16000)

      expect(session.signedIn).toBe(false)
      expect(peerMessage).toHaveBeenCalledWith(expect.objectContaining({ data: 'conflict' }))
      expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({
        message: expect.stringContaining('Conflicting identity operations'),
      }))
      await expect(session.signIn()).rejects.toThrow('Identity synchronization is incomplete')
      await expect(getAuthSession(config)).rejects.toThrow('Identity session invalidated')
    } finally {
      vi.useRealTimers()
    }
  })

  it('rejects sign-in while the completed logout is still clearing the cache', async () => {
    vi.useFakeTimers()
    try {
      client.getAllAccounts.mockReturnValue([account])
      const { getAuthSession } = await import('./authClient')
      const session = await getAuthSession(config)
      const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
      sender.postMessage('sign-out-start')
      sender.postMessage('sign-out')
      expect(session.syncing).toBe(true)
      sender.postMessage({
        type: 'sign-in',
        homeAccountId: account.homeAccountId,
        localAccountId: account.localAccountId,
      })
      client.getAllAccounts.mockReturnValue([])
      await vi.advanceTimersByTimeAsync(50)

      expect(session.signedIn).toBe(false)
      await expect(getAuthSession(config)).rejects.toThrow('Identity session invalidated')
    } finally {
      vi.useRealTimers()
    }
  })

  it('allows a new sign-in after the other tab completes logout', async () => {
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
    sender.postMessage('sign-out-start')
    client.getAllAccounts.mockReturnValue([])
    sender.postMessage('sign-out')
    expect(session.signedIn).toBe(false)
    expect(session.syncing).toBe(false)

    client.getAllAccounts.mockReturnValue([account])
    sender.postMessage({
      type: 'sign-in',
      homeAccountId: account.homeAccountId,
      localAccountId: account.localAccountId,
    })
    expect(session.signedIn).toBe(true)
    expect(session.syncing).toBe(false)
  })

  it('does not clear a conflict if sign-in overlaps this tab’s logout', async () => {
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    const changed = vi.fn()
    session.subscribe(changed)
    let finishLogout: (() => void) | undefined
    let correlationId = ''
    client.logoutRedirect.mockImplementation((request: { correlationId: string }) => {
      correlationId = request.correlationId
      return new Promise<void>((resolve) => { finishLogout = resolve })
    })

    const logout = session.signOut()
    const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
    sender.postMessage({
      type: 'sign-in',
      homeAccountId: account.homeAccountId,
      localAccountId: account.localAccountId,
    })
    client.getAllAccounts.mockReturnValue([])
    for (const callback of callbacks) {
      callback({ eventType: 'msal:logoutSuccess', correlationId })
    }
    finishLogout?.()

    await expect(logout).rejects.toThrow('Conflicting identity operations')
    expect(session.signedIn).toBe(false)
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({
      message: expect.stringContaining('Conflicting identity operations'),
    }))
    await expect(getAuthSession(config)).rejects.toThrow('Identity session invalidated')
  })

  it('waits for the matching account to reach the other tab cache', async () => {
    vi.useFakeTimers()
    try {
      const { getAuthSession } = await import('./authClient')
      const session = await getAuthSession(config)
      const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
      sender.postMessage({
        type: 'sign-in',
        homeAccountId: account.homeAccountId,
        localAccountId: account.localAccountId,
      })
      expect(session.syncing).toBe(true)
      expect(session.signedIn).toBe(false)
      client.getAllAccounts.mockReturnValue([account])
      await vi.advanceTimersByTimeAsync(50)
      expect(session.syncing).toBe(false)
      expect(session.signedIn).toBe(true)
    } finally {
      vi.useRealTimers()
    }
  })

  it('does not mistake a different cached account for the incoming session', async () => {
    vi.useFakeTimers()
    try {
      const { getAuthSession } = await import('./authClient')
      const session = await getAuthSession(config)
      client.getAllAccounts.mockReturnValue([{ ...account, homeAccountId: 'other' }])
      const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
      sender.postMessage({
        type: 'sign-in',
        homeAccountId: account.homeAccountId,
        localAccountId: account.localAccountId,
      })
      expect(session.signedIn).toBe(false)
      expect(session.syncing).toBe(true)
      client.getAllAccounts.mockReturnValue([account])
      await vi.advanceTimersByTimeAsync(50)
      expect(session.signedIn).toBe(true)
      expect(session.syncing).toBe(false)
    } finally {
      vi.useRealTimers()
    }
  })

  it('fails closed when the matching account never reaches the cache', async () => {
    vi.useFakeTimers()
    try {
      const { getAuthSession } = await import('./authClient')
      const session = await getAuthSession(config)
      const changed = vi.fn()
      session.subscribe(changed)
      const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
      sender.postMessage({
        type: 'sign-in',
        homeAccountId: account.homeAccountId,
        localAccountId: account.localAccountId,
      })
      await vi.advanceTimersByTimeAsync(5000)
      expect(session.signedIn).toBe(false)
      expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({
        message: 'Identity cache did not synchronize. Reload identity setup.',
      }))
      await expect(getAuthSession(config)).rejects.toThrow('Identity session invalidated')
    } finally {
      vi.useRealTimers()
    }
  })

  it('handles a sign-out that starts while another tab initializes', async () => {
    let finishInitialization: (() => void) | undefined
    client.initialize.mockImplementationOnce(() => new Promise<void>((resolve) => {
      finishInitialization = resolve
    }))
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    const pending = getAuthSession(config)
    const sender = new TestChannel(`poker-ai.auth.${config.clientId}`)
    sender.postMessage('sign-out-start')
    finishInitialization?.()
    const session = await pending
    expect(session.syncing).toBe(true)
    expect(session.signedIn).toBe(false)
    client.getAllAccounts.mockReturnValue([])
    sender.postMessage('sign-out')
    expect(session.syncing).toBe(false)
    expect(session.signedIn).toBe(false)
  })

  it('invalidates an existing tab if another detects multiple cached accounts', async () => {
    client.getAllAccounts.mockReturnValue([account])
    const first = await import('./authClient')
    const firstSession = await first.getAuthSession(config)
    const changed = vi.fn()
    firstSession.subscribe(changed)
    client.getAllAccounts.mockReturnValue([account, { ...account, homeAccountId: 'other' }])
    vi.resetModules()
    const second = await import('./authClient')
    await expect(second.getAuthSession(config)).rejects.toThrow('Multiple local test accounts')
    expect(firstSession.signedIn).toBe(false)
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({
      message: expect.stringContaining('Conflicting identity operations'),
    }))
  })

  it('refuses sign-out when the shared account changed unexpectedly', async () => {
    client.getAllAccounts.mockReturnValue([account])
    const { getAuthSession } = await import('./authClient')
    const session = await getAuthSession(config)
    client.getAllAccounts.mockReturnValue([{ ...account, homeAccountId: 'other' }])
    await expect(session.signOut()).rejects.toThrow('Conflicting identity operations')
    expect(client.logoutRedirect).not.toHaveBeenCalled()
    expect(session.signedIn).toBe(false)
  })

  it('provides actionable errors without echoing provider messages or tokens', async () => {
    const { authFailureMessage } = await import('./authClient')
    const error = new AuthError('access_denied', 'synthetic-sensitive-provider-message')
    expect(authFailureMessage(error)).toContain('cancelled or denied')
    expect(authFailureMessage(error)).not.toContain('synthetic-sensitive-provider-message')
    expect(authFailureMessage(new Error('synthetic-token'))).not.toContain('synthetic-token')
  })
})
