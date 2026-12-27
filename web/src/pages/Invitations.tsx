import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Alert, Button, Checkbox, FormControlLabel, Stack, TextField, Typography } from '@mui/material'
import { Link } from 'react-router-dom'
import type { components } from '../../../contracts/generated/poker-api-v1'
import { getAuthSession, type AuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { invitationRequest } from './invitationsApi'

type Acceptance = components['schemas']['InvitationAcceptance']

export function InvitationAcceptanceForm({ session }: { session: AuthSession }) {
  const [token, setToken] = useState(() => window.location.hash.slice(1))
  const [claimProfile, setClaimProfile] = useState(false)
  const [requestId, setRequestId] = useState('')
  const [proof, setProof] = useState('')
  const [result, setResult] = useState<Acceptance>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const active = useRef(false)
  const sending = useRef(false)
  const cancellation = useRef<AbortController | null>(null)
  useEffect(() => {
    const controller = new AbortController()
    cancellation.current = controller
    active.current = true
    if (window.location.hash)
      window.history.replaceState(null, '', window.location.pathname + window.location.search)
    return () => { active.current = false; controller.abort() }
  }, [])

  async function submit(event: FormEvent, verify: boolean) {
    event.preventDefault()
    if (sending.current) return
    sending.current = true
    setBusy(true)
    setError('')
    try {
      const accepted = await invitationRequest<Acceptance>(session,
        '/api/v1/invitations/' + (verify ? 'verify' : 'accept'), 'POST',
        verify ? { requestId, token: proof.trim() } : { token: token.trim(), claimProfile },
        cancellation.current?.signal)
      if (!active.current) return
      setResult(accepted)
      setRequestId(accepted.requestId)
      setToken('')
      setProof('')
    } catch (failure) {
      if (active.current) setError(failure instanceof Error ? failure.message : 'Could not confirm invitation acceptance.')
    } finally {
      sending.current = false
      if (active.current) setBusy(false)
    }
  }

  return <Stack spacing={2}>
    <Alert severity="warning">Local development capture only. Membership never automatically links profile history. Sign-in-method linking is unavailable.</Alert>
    {error && <Alert severity="error">{error}</Alert>}
    {result && <Alert severity={result.state === 'Accepted' ? 'success' : 'info'}>
      {result.state === 'Accepted' ? 'Membership accepted. Open Groups to check your access.'
        : result.state === 'AwaitingEmailProof' ? 'Email verification required. Obtain the separate proof from the local development mailbox.'
          : 'Request submitted. Wait for an authorized manager to approve it.'}
    </Alert>}
    {!result && <Stack component="form" spacing={2} onSubmit={event => void submit(event, false)}>
      <TextField label="Invitation token" type="password" autoComplete="off" value={token} required disabled={busy}
        onChange={event => setToken(event.target.value)} slotProps={{ htmlInput: { maxLength: 64 } }} />
      <FormControlLabel label="Explicitly request the profile offered by this invitation"
        control={<Checkbox checked={claimProfile} disabled={busy}
          onChange={event => setClaimProfile(event.target.checked)} />} />
      <Button type="submit" disabled={busy || !token.trim()}>Accept invitation</Button>
    </Stack>}
    {(!result || result.state === 'AwaitingEmailProof') &&
      <Stack component="form" spacing={2} onSubmit={event => void submit(event, true)}>
        <Typography>Resume a mailbox challenge using its request ID and proof token. They must belong to this signed-in account.</Typography>
        <Typography>If proof expires or arrives too late, ask the manager to revoke the original
          invitation and create a replacement. Give them the invitation ID from the captured
          invitation message, not either secret. Accept the replacement and use its new proof.</Typography>
        <TextField label="Email verification request ID" value={requestId} required disabled={busy}
          onChange={event => setRequestId(event.target.value)} />
        <TextField label="Email proof token" type="password" autoComplete="off" value={proof} required disabled={busy}
          onChange={event => setProof(event.target.value)} slotProps={{ htmlInput: { maxLength: 64 } }} />
        <Button type="submit" disabled={busy || !requestId || !proof.trim()}>Verify invitation email</Button>
      </Stack>}
    <Button component={Link} to="/groups">Open Groups</Button>
  </Stack>
}

export default function InvitationsPage() {
  const [configuration] = useState(() => readAuthConfig(import.meta.env, window.location.origin))
  const [identity, setIdentity] = useState<{ session: AuthSession; accountKey?: string }>()
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  useEffect(() => {
    let active = true
    let unsubscribe: (() => void) | undefined
    if (!configuration.valid || !configuration.config.apiScope) return
    void getAuthSession(configuration.config).then(current => {
      if (!active) return
      unsubscribe = current.subscribe(failure => {
        if (!active) return
        setLoading(false)
        setError(failure ? 'Identity synchronization failed. Reload and sign in again.' : '')
        setIdentity(!failure && current.signedIn && !current.syncing
          ? { session: current, accountKey: current.accountKey } : undefined)
      })
    }).catch(() => {
      if (active) { setLoading(false); setError('Could not initialize the identity session.') }
    })
    return () => { active = false; unsubscribe?.() }
  }, [configuration])

  if (!configuration.valid) return <Alert severity="error">{configuration.message}</Alert>
  if (!configuration.config.apiScope) return <Alert severity="error">Configure API authentication before accepting invitations.</Alert>
  return <Stack spacing={2}>
    {error && <Alert severity="error">{error}</Alert>}
    {loading && <Typography role="status">Checking identity session...</Typography>}
    {!loading && !identity && <>
      <Typography>Sign in first, then reopen the invitation link. Do not paste tokens into sign-in URLs.</Typography>
      <Button component={Link} to="/sign-in">Go to sign-in</Button>
    </>}
    {identity && <InvitationAcceptanceForm key={identity.accountKey} session={identity.session} />}
  </Stack>
}
