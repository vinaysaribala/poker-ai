import { useEffect, useState } from 'react'
import { Button, Paper, Stack, Typography } from '@mui/material'
import { Link, useLocation } from 'react-router-dom'
import { StatusAlert } from '../components/StatusAlert'
import { readAuthConfig } from '../auth/authConfig'
import { authFailureMessage, getAuthSession, type AuthSession } from '../auth/authClient'

type State =
  | { status: 'loading' }
  | { status: 'error'; message: string }
  | { status: 'ready'; session: AuthSession }

export default function IdentitySpike() {
  const { pathname } = useLocation()
  const [configuration] = useState(() => readAuthConfig(import.meta.env, window.location.origin))
  const [state, setState] = useState<State>({ status: 'loading' })
  const [operation, setOperation] = useState<'sign-in' | 'sign-out' | null>(null)
  const [operationError, setOperationError] = useState('')
  const readySession = state.status === 'ready' ? state.session : null

  useEffect(() => {
    let active = true
    async function initialize() {
      try {
        if (!configuration.valid) {
          if (active) setState({ status: 'error', message: configuration.message })
          return
        }
        const session = await getAuthSession(configuration.config)
        if (active) setState({ status: 'ready', session })
      } catch (error) {
        if (active) setState({ status: 'error', message: authFailureMessage(error) })
      } finally {
        if (active && pathname === '/auth/callback' && window.location.pathname === '/auth/callback') {
          window.history.replaceState(null, '', '/auth/callback')
        }
      }
    }
    void initialize()
    return () => { active = false }
  }, [configuration, pathname])

  useEffect(() => {
    if (!readySession) return
    return readySession.subscribe((error) => {
      if (error) setState({ status: 'error', message: authFailureMessage(error) })
      else setState({ status: 'ready', session: readySession })
    })
  }, [readySession])

  async function interact(action: 'sign-in' | 'sign-out') {
    if (state.status !== 'ready' || operation) return
    setOperation(action)
    setOperationError('')
    try {
      if (action === 'sign-in') await state.session.signIn()
      else await state.session.signOut()
    } catch (error) {
      const message = authFailureMessage(error)
      if (action === 'sign-out') setState({ status: 'error', message })
      else setOperationError(message)
      setOperation(null)
    }
  }

  return (
    <Stack spacing={2}>
      <StatusAlert tone="warning" title="Identity validation spike">
        Test accounts only. This browser sign-in alone grants no group membership, profile history
        or financial authority. Group settings require separate API configuration and authorization.
        The other routes remain synthetic prototypes.
      </StatusAlert>
      <Paper sx={{ p: { xs: 2, md: 3 } }}>
        <Stack spacing={2}>
          <Typography component="h2" variant="h2">Test identity sign-in</Typography>
          <Typography>
            Depending on the customer tenant configuration, the Entra-hosted page may offer
            email one-time passcode, Google or personal Microsoft accounts.
            Account linking and recovery are not implemented here.
          </Typography>
          {state.status === 'loading' && (
            <StatusAlert tone="info" title="Checking identity session">
              Processing the local MSAL session. No sign-in starts automatically.
            </StatusAlert>
          )}
          {state.status === 'error' && (
            <>
              <StatusAlert tone="error" title="Identity setup or callback failed">
                {state.message}
              </StatusAlert>
              <Button href="/sign-in" variant="outlined">Reload identity setup</Button>
            </>
          )}
          {state.status === 'ready' && (
            <>
              <StatusAlert
                tone={state.session.syncing ? 'info' : state.session.signedIn ? 'success' : 'info'}
                title={state.session.syncing
                  ? 'Updating identity session'
                  : state.session.signedIn ? 'Browser identity session available' : 'Not signed in'}
              >
                {state.session.syncing
                  ? 'Waiting for an identity operation in another tab to finish.'
                  : state.session.signedIn
                  ? 'MSAL has a browser identity session. No identity details or tokens are displayed; this is not server authorization.'
                  : pathname === '/auth/callback' && !state.session.receivedRedirect
                    ? 'No completed sign-in response is available. If you just signed out, the local session is now cleared. Otherwise, start sign-in below.'
                    : 'Use your dedicated test account. Sign-in remains on the configured customer tenant.'}
              </StatusAlert>
              <Button
                variant="contained"
                disabled={operation !== null || state.session.syncing}
                onClick={() => void interact(state.session.signedIn ? 'sign-out' : 'sign-in')}
              >
                {operation ? 'Redirecting…' : state.session.signedIn ? 'Sign out of Entra' : 'Continue to Entra sign-in'}
              </Button>
            </>
          )}
          {operationError && (
            <StatusAlert tone="error" title="Identity operation failed">{operationError}</StatusAlert>
          )}
          <Button component={Link} to="/" variant="outlined">Return to synthetic prototype</Button>
        </Stack>
      </Paper>
    </Stack>
  )
}
