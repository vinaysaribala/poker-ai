import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Alert, Button, Checkbox, FormControlLabel, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { invitationRequest } from './invitationsApi'

type Profile = components['schemas']['GroupProfile']
type Management = components['schemas']['ClaimManagement']
type Pending = components['schemas']['PendingClaim']
type Decision = components['schemas']['ClaimDecision']
type Receipt = components['schemas']['ClaimReceipt']

const emailHint = 'Use a synthetic email ending in .invalid'
const mobileHint = 'a synthetic mobile number from +12025550100 to +12025550199'

// Each form is keyed to the current account and, for owner actions, the group.
function useClaimAction() {
  const active = useRef<AbortController | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  useEffect(() => () => { active.current?.abort() }, [])

  async function run(action: (signal: AbortSignal) => Promise<void>) {
    if (active.current) return
    const controller = new AbortController()
    active.current = controller
    setBusy(true)
    setError('')
    try {
      await action(controller.signal)
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Claim operation failed.')
    } finally {
      active.current = null
      if (!controller.signal.aborted) setBusy(false)
    }
  }
  return { busy, error, run, clearError: () => setError('') }
}

export function ClaimProfile({ session }: { session: AuthSession }) {
  const [expanded, setExpanded] = useState(false)
  return <Paper sx={{ p: 2 }}>
    <Button aria-expanded={expanded} onClick={() => setExpanded(!expanded)}>Claim a profile</Button>
    {expanded && <ClaimForm session={session} />}
  </Paper>
}

function ClaimForm({ session }: { session: AuthSession }) {
  const [code, setCode] = useState('')
  const [contact, setContact] = useState('')
  const [token, setToken] = useState('')
  const [requestId, setRequestId] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const { busy, error, run, clearError } = useClaimAction()

  function submit(event: FormEvent) {
    event.preventDefault()
    void run(async signal => {
      if (!requestId) {
        const receipt = await invitationRequest<Receipt>(session, '/api/v1/claims/start', 'POST',
          { code: code.trim(), contact: contact.trim() }, signal)
        setRequestId(receipt.requestId)
        setCode('')
        setContact('')
      } else {
        const verified = await invitationRequest<boolean>(session, '/api/v1/claims/verify', 'POST',
          { requestId, token: token.trim() }, signal)
        setToken('')
        if (!verified) throw new Error('Proof invalid or expired. Check the token or start again.')
        setSubmitted(true)
        setRequestId('')
      }
    })
  }

  if (submitted) return <Alert severity="info">
    Contact verified. If a profile matches, the group owner can review your request.
    Reopen Groups after approval to check your access.
  </Alert>

  return <Stack spacing={2} component="form" onSubmit={submit} autoComplete="off">
    {error && <Alert severity="error">{error}</Alert>}
    {!requestId ? <>
      <Typography>Ask the group owner for a claim code. Local tests only. No email or SMS will be sent.</Typography>
      <TextField label="Group claim code" type="password" value={code} onChange={e => setCode(e.target.value)}
        required disabled={busy} autoComplete="off" />
      <TextField label="Profile email or mobile" value={contact} onChange={e => setContact(e.target.value)}
        helperText={emailHint + ' or ' + mobileHint + '.'} required disabled={busy} autoComplete="off" />
      <Button type="submit" disabled={busy || !contact.trim() || !code.trim()}>Get verification code</Button>
    </> : <>
      <Typography sx={{ overflowWrap: 'anywhere' }}>
        Find the proof token for request {requestId} in the local development mailbox. Keep the token private.
      </Typography>
      <TextField label="Claim proof token" type="password" value={token} required disabled={busy}
        autoComplete="off" onChange={e => setToken(e.target.value)} />
      <Button type="submit" disabled={busy || !token.trim()}>Verify and request access</Button>
      <Button disabled={busy} onClick={() => { setRequestId(''); setToken(''); clearError() }}>Start again</Button>
    </>}
  </Stack>
}

function ReviewClaim({ request, busy, decide }: {
  request: Pending; busy: boolean; decide: (decision: Decision) => void
}) {
  const [selectedId, setSelectedId] = useState(request.candidates.length === 1 ? request.candidates[0].profileId : '')
  const [confirmed, setConfirmed] = useState(false)
  const selected = request.candidates.find(candidate => candidate.profileId === selectedId)
  return <Stack spacing={1}>
    <Typography sx={{ overflowWrap: 'anywhere' }}>Applicant account {request.accountId}</Typography>
    <Typography>Expires {new Date(request.expiresAt).toLocaleString()}</Typography>
    {request.candidates.length > 0 ? <>
      <TextField select label="Matching profile" value={selectedId} disabled={busy}
        helperText="Confirm the player's identity privately. Approval links existing game history."
        onChange={event => { setSelectedId(event.target.value); setConfirmed(false) }}>
        {request.candidates.map(candidate => <MenuItem key={candidate.profileId} value={candidate.profileId}
          sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}>
          {candidate.displayName} ({candidate.profileId})
        </MenuItem>)}
      </TextField>
      <FormControlLabel control={<Checkbox disabled={busy || !selected} checked={confirmed}
        onChange={event => setConfirmed(event.target.checked)} />} label="I confirmed the applicant matches this profile" />
      <Button disabled={busy || !confirmed || !selected} onClick={() => {
        if (selected && confirmed) decide({ approve: true, profileId: selected.profileId,
          profileVersion: selected.version, confirmIdentity: true })
      }}>Approve profile claim</Button>
    </> : <Typography>No available profile. Do not reassign existing links.</Typography>}
    <Button disabled={busy} onClick={() => decide({
      approve: false, profileId: null, profileVersion: null, confirmIdentity: false,
    })}>Decline profile claim</Button>
  </Stack>
}

export function ClaimManager({ session, groupId, profiles, onRefresh }: {
  session: AuthSession; groupId: string; profiles: Profile[]; onRefresh: (profiles: Profile[]) => void
}) {
  const path = '/api/v1/groups/' + groupId
  const claims = path + '/claims'
  const { busy, error, run } = useClaimAction()
  const [management, setManagement] = useState<Management>()
  const [notice, setNotice] = useState('')
  const [profileId, setProfileId] = useState('')
  const [email, setEmail] = useState('')
  const [mobile, setMobile] = useState('')
  const [replace, setReplace] = useState(false)
  const [rotate, setRotate] = useState(false)
  const available = profiles.filter(profile => profile.isAccountless)
  const profile = available.find(item => item.id === profileId)

  function resetContacts(id = '') {
    setProfileId(id)
    setEmail('')
    setMobile('')
    setReplace(false)
  }

  function refresh(action?: (signal: AbortSignal) => Promise<string>) {
    void run(async signal => {
      setManagement(undefined)
      setNotice('')
      setRotate(false)
      resetContacts()
      if (action) setNotice(await action(signal))
      const [next, updated] = await Promise.all([
        invitationRequest<Management>(session, claims, 'GET', undefined, signal),
        invitationRequest<Profile[]>(session, path + '/profiles', 'GET', undefined, signal),
      ])
      if (!signal.aborted) {
        onRefresh(updated)
        setManagement(next)
      }
    })
  }

  function save(event: FormEvent) {
    event.preventDefault()
    if (!profile || !replace) return
    refresh(async signal => {
      await invitationRequest(session, claims + '/contacts/' + profile.id, 'PUT',
        { email: email.trim() || null, mobile: mobile.trim() || null, expectedVersion: profile.version }, signal)
      return 'Profile contacts updated. Applicants must verify again after a contact change.'
    })
  }

  return <Paper sx={{ p: 3 }}>
    <Stack spacing={2}>
      <Typography component="h2" variant="h2">Profile claims</Typography>
      <Button disabled={busy} onClick={() => refresh()}>{management ? 'Refresh profile claims' : 'Manage profile claims'}</Button>
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
      {management && <>
        <Typography>Share this group's code with intended claimants.</Typography>
        {management.code && <TextField label="Current group code" value={management.code}
          slotProps={{ input: { readOnly: true } }} />}
        {management.code && <FormControlLabel control={<Checkbox checked={rotate} disabled={busy}
          onChange={e => setRotate(e.target.checked)} />} label="Invalidate this code and all pending profile claims" />}
        <Button disabled={busy || (!!management.code && !rotate)} onClick={() => refresh(async signal => {
          await invitationRequest(session, claims + '/code', 'POST', undefined, signal)
          return 'Group claim code created.'
        })}>{management.code ? 'Replace group code' : 'Create group code'}</Button>
        <Typography component="h3" variant="h6">Pending profile claims</Typography>
        {management.requests.length === 0 && <Typography>No pending profile claims.</Typography>}
        {management.requests.map(request => <ReviewClaim key={request.requestId} request={request} busy={busy}
          decide={decision => refresh(async signal => {
            await invitationRequest(session, claims + '/requests/' + request.requestId + '/decision', 'POST', decision, signal)
            return decision.approve ? 'Profile claim approved.' : 'Profile claim declined.'
          })} />)}
        <Typography component="h3" variant="h6">Set profile contacts</Typography>
        {available.length === 0 ? <Typography>Create an unlinked profile first.</Typography>
          : <Stack component="form" spacing={2} onSubmit={save} autoComplete="off">
            <TextField select label="Unlinked profile" value={profileId} disabled={busy}
              onChange={event => resetContacts(event.target.value)}>
              {available.map(item => <MenuItem key={item.id} value={item.id}
                sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}>
                {item.displayName} ({item.id})
              </MenuItem>)}
            </TextField>
            {profile && <>
              <TextField label="Claim email" value={email} disabled={busy} autoComplete="off"
                helperText={emailHint + '.'} onChange={e => { setEmail(e.target.value); setReplace(false) }} />
              <TextField label="Claim mobile" value={mobile} disabled={busy} autoComplete="off"
                helperText={'Use ' + mobileHint + '.'} onChange={e => { setMobile(e.target.value); setReplace(false) }} />
              <FormControlLabel control={<Checkbox checked={replace} disabled={busy}
                onChange={e => setReplace(e.target.checked)} />}
                label="Replace both contacts. Blank fields remove existing values." />
              <Button type="submit" disabled={busy || !replace}>Save profile contacts</Button>
            </>}
          </Stack>}
      </>}
    </Stack>
  </Paper>
}
