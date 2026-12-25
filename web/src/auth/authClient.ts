import {
  AuthError,
  BrowserCacheLocation,
  EventType,
  LogLevel,
  PublicClientApplication,
  type AccountInfo,
  type IPublicClientApplication,
} from '@azure/msal-browser'
import type { AuthConfig } from './authConfig'

export type AuthSession = {
  readonly accountKey?: string
  signedIn: boolean
  receivedRedirect: boolean
  syncing: boolean
  signIn: () => Promise<void>
  signOut: () => Promise<void>
  getAccessToken: () => Promise<string>
  subscribe: (listener: (error?: Error) => void) => () => void
}

let startup: Promise<AuthSession> | undefined
let sessionInvalidated = false

class AuthSessionError extends Error {}

const multipleAccountsMessage = 'Multiple local test accounts were detected. Close the test tabs and clear localhost site data before signing in again. This does not sign out upstream providers.'
const conflictMessage = 'Conflicting identity operations were detected. Reload identity setup; if the conflict persists, close the test tabs and clear localhost site data.'

type SignInMessage = {
  type: 'sign-in'
  homeAccountId: string
  localAccountId: string
}

function isSignInMessage(message: unknown): message is SignInMessage {
  return typeof message === 'object' && message !== null &&
    'type' in message && message.type === 'sign-in' &&
    'homeAccountId' in message && typeof message.homeAccountId === 'string' &&
    'localAccountId' in message && typeof message.localAccountId === 'string'
}

function isSameAccount(
  account: AccountInfo,
  identity: Pick<AccountInfo, 'homeAccountId' | 'localAccountId'>,
): boolean {
  return account.homeAccountId === identity.homeAccountId &&
    account.localAccountId === identity.localAccountId
}

export function authFailureMessage(error: unknown): string {
  if (error instanceof AuthSessionError) return error.message
  if (error instanceof AuthError) {
    if (error.errorCode === 'user_cancelled' || error.errorCode === 'access_denied') {
      return 'Sign-in was cancelled or denied. No application access was granted. Start again when ready.'
    }
    if (error.errorCode === 'interaction_in_progress') {
      return 'Another sign-in interaction is in progress. Complete it or close this test tab and start again.'
    }
  }
  return 'The identity operation could not be completed safely. No application access was granted. Reopen /sign-in to retry; check the tenant, user-flow association and registered redirect URI if it persists. Do not copy tokens or callback URLs into logs or chat.'
}

async function initializeSession(
  client: IPublicClientApplication,
  config: AuthConfig,
): Promise<AuthSession> {
  const channel = new BroadcastChannel(`poker-ai.auth.${config.clientId}`)
  const queued: unknown[] = []
  const queueMessage = (event: MessageEvent<unknown>) => { queued.push(event.data) }
  channel.addEventListener('message', queueMessage)
  let response
  try {
    await client.initialize()
    response = await client.handleRedirectPromise({ navigateToLoginRequestUrl: false })
  } catch (error) {
    channel.close()
    throw error
  }
  if (response && !response.account) {
    channel.close()
    throw new Error('Missing identity account in redirect response.')
  }
  const accounts = client.getAllAccounts()
  let account: AccountInfo | null = accounts.length === 1 ? accounts[0] : null

  if (accounts.length > 1) {
    channel.postMessage('conflict')
    channel.close()
    throw new AuthSessionError(multipleAccountsMessage)
  }
  if (response?.account && (!account ||
      response.account.homeAccountId !== account.homeAccountId ||
      response.account.localAccountId !== account.localAccountId ||
      response.account.tenantId.toLowerCase() !== account.tenantId.toLowerCase())) {
    channel.postMessage('conflict')
    channel.close()
    throw new Error('Redirect identity does not match the cached account.')
  }
  if (account && account.tenantId.toLowerCase() !== config.tenantId.toLowerCase()) {
    channel.close()
    throw new Error('Unexpected identity tenant.')
  }
  client.setActiveAccount(account)

  const listeners = new Set<(error?: Error) => void>()
  let receivedRedirect = response !== null
  let syncing = false
  let syncError: Error | undefined
  let updateVersion = 0
  let remoteLogoutPending = false
  let logoutCorrelationId: string | undefined
  let pendingTimeout: ReturnType<typeof setTimeout> | undefined

  function notify(error?: Error) {
    for (const listener of listeners) listener(error)
  }

  function failSync(error: Error) {
    sessionInvalidated = true
    syncError = error
    updateVersion += 1
    clearTimeout(pendingTimeout)
    remoteLogoutPending = false
    account = null
    syncing = false
    notify(error)
  }

  async function synchronize(expected: SignInMessage | 'signed-out', version: number) {
    // MSAL updates its in-memory cache separately from this channel's notifications.
    for (let attempt = 0; attempt < 100; attempt += 1) {
      if (version !== updateVersion) return
      const cached = client.getAllAccounts()
      if (cached.length > 1) {
        channel.postMessage('conflict')
        throw new AuthSessionError(multipleAccountsMessage)
      }
      if (expected === 'signed-out' && cached.length === 0) {
        remoteLogoutPending = false
        account = null
        syncing = false
        notify()
        return
      }
      if (expected !== 'signed-out' && cached.length === 1 && isSameAccount(cached[0], expected)) {
        if (cached[0].tenantId.toLowerCase() !== config.tenantId.toLowerCase()) {
          throw new Error('Unexpected identity tenant.')
        }
        account = cached[0]
        syncing = false
        notify()
        return
      }
      await new Promise((resolve) => setTimeout(resolve, 50))
    }
    throw new Error('Identity cache did not synchronize. Reload identity setup.')
  }

  function handleMessage(message: unknown) {
    if (sessionInvalidated) return
    if (!isSignInMessage(message) && message !== 'sign-out-start' &&
        message !== 'sign-out' && message !== 'sign-out-failed' && message !== 'conflict') return

    if (isSignInMessage(message) && (remoteLogoutPending || logoutCorrelationId)) {
      channel.postMessage('conflict')
      failSync(new AuthSessionError(conflictMessage))
      return
    }

    updateVersion += 1
    const version = updateVersion
    clearTimeout(pendingTimeout)
    receivedRedirect = false
    if (message === 'conflict') {
      failSync(new AuthSessionError(conflictMessage))
      return
    }
    if (message === 'sign-out-failed') {
      failSync(new Error('Sign-out failed in another tab. Reload identity setup.'))
      return
    }
    if (isSignInMessage(message) && account && !isSameAccount(account, message)) {
      channel.postMessage('conflict')
      failSync(new AuthSessionError(conflictMessage))
      return
    }
    syncing = true
    if (message === 'sign-out-start') {
      remoteLogoutPending = true
      account = null
      notify()
      pendingTimeout = setTimeout(() => {
        if (version === updateVersion) {
          failSync(new Error('Sign-out in another tab did not finish. Reload identity setup.'))
        }
      }, 15000)
      return
    }
    if (message === 'sign-out') remoteLogoutPending = true
    notify()
    void synchronize(isSignInMessage(message) ? message : 'signed-out', version)
      .catch((error: unknown) => {
        if (version === updateVersion) {
          failSync(error instanceof Error ? error : new Error('Identity synchronization failed.'))
        }
      })
  }

  const callbackId = client.addEventCallback((event) => {
    if (!sessionInvalidated && event.eventType === EventType.LOGOUT_SUCCESS &&
        logoutCorrelationId && event.correlationId === logoutCorrelationId) {
      account = null
      syncing = false
      notify()
      channel.postMessage('sign-out')
    }
  }, [EventType.LOGOUT_SUCCESS])
  if (!callbackId) {
    channel.close()
    throw new Error('Could not monitor identity sign-out.')
  }

  const session: AuthSession = {
    get accountKey() {
      return account ? JSON.stringify([account.homeAccountId, account.localAccountId, account.tenantId]) : undefined
    },
    get signedIn() { return account !== null },
    get receivedRedirect() { return receivedRedirect },
    get syncing() { return syncing },
    subscribe: (listener) => {
      listeners.add(listener)
      listener(syncError)
      return () => { listeners.delete(listener) }
    },
    signIn: async () => {
      if (syncing || sessionInvalidated) throw new Error('Identity synchronization is incomplete.')
      const cached = client.getAllAccounts()
      if (cached.length > 1 || (cached[0] &&
          cached[0].tenantId.toLowerCase() !== config.tenantId.toLowerCase())) {
        const error = new AuthSessionError(conflictMessage)
        channel.postMessage('conflict')
        failSync(error)
        throw error
      }
      if (cached.length === 1) {
        account = cached[0]
        notify()
        throw new AuthSessionError('Sign out before switching accounts.')
      }
      await client.loginRedirect({
        scopes: ['openid', 'profile', ...(config.apiScope ? [config.apiScope] : [])],
        prompt: 'select_account',
        redirectUri: config.redirectUri,
      })
    },
    getAccessToken: async () => {
      if (syncing || sessionInvalidated || !account) {
        throw new AuthSessionError('Sign in before accessing group settings.')
      }
      if (!config.apiScope) {
        throw new AuthSessionError('Configure VITE_POKER_API_SCOPE before accessing the API.')
      }
      const currentAccount = account
      const version = updateVersion
      const cached = client.getAllAccounts()
      if (cached.length !== 1 || !isSameAccount(cached[0], currentAccount) ||
          cached[0].tenantId.toLowerCase() !== config.tenantId.toLowerCase()) {
        const error = new AuthSessionError(conflictMessage)
        channel.postMessage('conflict')
        failSync(error)
        throw error
      }
      const response = await client.acquireTokenSilent({ account: currentAccount, scopes: [config.apiScope] })
      const latest = client.getAllAccounts()
      if (sessionInvalidated || syncing || version !== updateVersion || !account ||
          !isSameAccount(account, currentAccount) || !response.account ||
          !isSameAccount(response.account, currentAccount) ||
          response.account.tenantId.toLowerCase() !== config.tenantId.toLowerCase() ||
          latest.length !== 1 || !isSameAccount(latest[0], currentAccount) ||
          latest[0].tenantId.toLowerCase() !== config.tenantId.toLowerCase() ||
          !response.accessToken) {
        const error = new AuthSessionError('The identity session changed. Reload and sign in again.')
        if (!sessionInvalidated && version === updateVersion) {
          channel.postMessage('conflict')
          failSync(error)
        }
        throw error
      }
      return response.accessToken
    },
    signOut: async () => {
      if (syncing || sessionInvalidated) throw new Error('Identity synchronization is incomplete.')
      if (!account) throw new AuthSessionError('No local identity session is available to sign out.')
      const cached = client.getAllAccounts()
      if (cached.length !== 1 || !isSameAccount(cached[0], account) ||
          cached[0].tenantId.toLowerCase() !== config.tenantId.toLowerCase()) {
        const error = new AuthSessionError(conflictMessage)
        channel.postMessage('conflict')
        failSync(error)
        throw error
      }
      try {
        logoutCorrelationId = crypto.randomUUID()
        channel.postMessage('sign-out-start')
        await client.logoutRedirect({
          account,
          correlationId: logoutCorrelationId,
          postLogoutRedirectUri: config.redirectUri,
        })
        if (sessionInvalidated) throw syncError ?? new Error('Identity synchronization failed.')
      } catch (error) {
        failSync(error instanceof Error ? error : new Error('Identity sign-out failed.'))
        channel.postMessage('sign-out-failed')
        throw error
      } finally {
        logoutCorrelationId = undefined
      }
    },
  }
  channel.removeEventListener('message', queueMessage)
  channel.addEventListener('message', (event: MessageEvent<unknown>) => { handleMessage(event.data) })
  channel.addEventListener('messageerror', () => {
    failSync(new Error('Identity synchronization failed. Reload identity setup.'))
  })
  if (response && queued.some((message) =>
    isSignInMessage(message) || message === 'sign-out-start' ||
    message === 'sign-out' || message === 'sign-out-failed' || message === 'conflict')) {
    channel.postMessage('conflict')
    channel.close()
    throw new AuthSessionError('Concurrent identity operations were detected. Reload identity setup.')
  }
  for (const message of queued) handleMessage(message)
  if (syncError) throw syncError
  if (response && account) channel.postMessage({
    type: 'sign-in',
    homeAccountId: account.homeAccountId,
    localAccountId: account.localAccountId,
  } satisfies SignInMessage)
  return session
}

export function getAuthSession(config: AuthConfig): Promise<AuthSession> {
  if (sessionInvalidated) {
    return Promise.reject(new Error('Identity session invalidated. Reload identity setup.'))
  }
  // Share redirect processing across React StrictMode mounts; MSAL owns state, nonce and PKCE.
  startup ??= initializeSession(new PublicClientApplication({
    auth: {
      clientId: config.clientId,
      authority: config.authority,
      knownAuthorities: [new URL(config.authority).hostname],
      redirectUri: config.redirectUri,
      postLogoutRedirectUri: config.redirectUri,
    },
    cache: { cacheLocation: BrowserCacheLocation.LocalStorage },
    system: {
      allowPlatformBroker: false,
      loggerOptions: {
        piiLoggingEnabled: false,
        logLevel: LogLevel.Error,
        // Surface redacted errors in the page, not SDK messages containing provider data.
        loggerCallback: () => {},
      },
    },
  }), config)
  return startup
}
