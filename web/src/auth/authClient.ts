import {
  AuthError,
  BrowserCacheLocation,
  LogLevel,
  PublicClientApplication,
  type AccountInfo,
  type IPublicClientApplication,
} from '@azure/msal-browser'
import type { AuthConfig } from './authConfig'

export type AuthSession = {
  signedIn: boolean
  receivedRedirect: boolean
  signIn: () => Promise<void>
  signOut: () => Promise<void>
}

let startup: Promise<AuthSession> | undefined
let sessionInvalidated = false

export function authFailureMessage(error: unknown): string {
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
  await client.initialize()
  const response = await client.handleRedirectPromise({ navigateToLoginRequestUrl: false })
  if (response && !response.account) {
    throw new Error('Missing identity account in redirect response.')
  }
  const accounts = client.getAllAccounts()
  const account: AccountInfo | null = response?.account ??
    client.getActiveAccount() ??
    (accounts.length === 1 ? accounts[0] : null)

  if (accounts.length > 1 && !account) {
    throw new Error('Ambiguous cached identity. Use an isolated test tab.')
  }
  if (account && account.tenantId.toLowerCase() !== config.tenantId.toLowerCase()) {
    throw new Error('Unexpected identity tenant.')
  }
  client.setActiveAccount(account)

  return {
    signedIn: account !== null,
    receivedRedirect: response !== null,
    signIn: () => client.loginRedirect({
      scopes: ['openid', 'profile'],
      prompt: 'select_account',
      redirectUri: config.redirectUri,
    }),
    signOut: async () => {
      try {
        await client.logoutRedirect({
          account,
          postLogoutRedirectUri: config.redirectUri,
        })
      } catch (error) {
        // Logout may clear MSAL's cache before failing; require a reload instead of reusing this snapshot.
        sessionInvalidated = true
        throw error
      }
    },
  }
}

export function getAuthSession(config: AuthConfig): Promise<AuthSession> {
  if (sessionInvalidated) {
    return Promise.reject(new Error('Identity session invalidated after failed logout. Reload identity setup.'))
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
    cache: { cacheLocation: BrowserCacheLocation.SessionStorage },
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
