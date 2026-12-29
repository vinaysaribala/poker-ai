import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Alert, Button, Checkbox, FormControlLabel, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { invitationRequest } from './invitationsApi'

type Management = components['schemas']['InvitationManagement']
type Created = components['schemas']['InvitationCreated']
type Profile = components['schemas']['GroupProfile']
type PolicyUpdated = components['schemas']['InvitationPolicyUpdated']
type Version = components['schemas']['GroupSettings']['settingsVersion']
type Verification = { requestId: string; profileId: string; profileVersion: Version }

export function InvitationManager({ groupId, session, profiles, isOwner, settingsVersion, onPolicyUpdated }: {
  groupId: string; session: AuthSession; profiles: Profile[]; isOwner: boolean; settingsVersion: Version
  onPolicyUpdated: (expectedVersion: Version, updatedVersion: Version) => void
}) {
  const path = `/api/v1/groups/${groupId}/invitations`
  const [management, setManagement] = useState<Management>()
  const [email, setEmail] = useState('')
  const [profileId, setProfileId] = useState('')
  const [link, setLink] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const [verified, setVerified] = useState<Verification[]>([])
  const mounted = useRef(false)
  const sending = useRef(false)
  const cancellation = useRef<AbortController | null>(null)

  function applyManagement(result: Management) {
    setManagement(result)
    setVerified(previous => previous.filter(verification => result.requests.some(request =>
      request.id === verification.requestId && request.profileId === verification.profileId
      && request.profileVersion === verification.profileVersion)))
  }

  useEffect(() => {
    const controller = new AbortController()
    cancellation.current = controller
    mounted.current = true
    void invitationRequest<Management>(session, path, 'GET', undefined, controller.signal).then(result => {
      if (!controller.signal.aborted) applyManagement(result)
    }).catch(failure => {
      if (!controller.signal.aborted) setError(failure instanceof Error ? failure.message : 'Could not load invitations.')
    })
    return () => { mounted.current = false; controller.abort() }
  }, [session, path])

  async function perform(action?: () => Promise<void>) {
    if (sending.current) return
    sending.current = true
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await action?.()
      if (!mounted.current) return
      const current = await invitationRequest<Management>(session, path, 'GET', undefined, cancellation.current?.signal)
      if (mounted.current) applyManagement(current)
    } catch (failure) {
      if (mounted.current) {
        setVerified([])
        setError(failure instanceof Error ? failure.message : 'The invitation operation failed.')
      }
    } finally {
      sending.current = false
      if (mounted.current) setBusy(false)
    }
  }

  function create(event: FormEvent) {
    event.preventDefault()
    setLink('')
    void perform(async () => {
      const created = await invitationRequest<Created>(session, path, 'POST', {
        email: email.trim() || null, profileId: profileId || null,
      }, cancellation.current?.signal)
      if (!mounted.current) return
      if (created.token) setLink(`${window.location.origin}/invitations#${created.token}`)
      setNotice(created.token
        ? 'Single-use link created. Share only with the intended synthetic test participant. Acceptance requires approval.'
        : 'Synthetic invitation queued for local capture only. No email was sent.')
    })
  }

  return <Paper sx={{ p: 3 }}>
    <Stack spacing={2}>
      <Typography component="h2" variant="h2">Local invitations</Typography>
      <Alert severity="warning">Development tests only. No external email is sent. Sign-in-method linking is unavailable.</Alert>
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
      <Button disabled={busy} onClick={() => void perform()}>Refresh invitations</Button>
      {management && <>
        {isOwner && <FormControlLabel label="Require approval for email membership"
          control={<Checkbox checked={management.requireEmailApproval} disabled={busy}
            onChange={event => {
              const requireEmailApproval = event.target.checked
              const expectedVersion = settingsVersion
              void perform(async () => {
                const updated = await invitationRequest<PolicyUpdated>(session, path + '/policy', 'PUT',
                  { requireEmailApproval, expectedVersion }, cancellation.current?.signal)
                if (mounted.current) onPolicyUpdated(expectedVersion, updated.settingsVersion)
              })
            }} />} />}
        <Stack component="form" spacing={2} onSubmit={create}>
          <TextField label="Synthetic invitation email" value={email} disabled={busy}
            helperText="Use a .invalid address for local capture, or leave empty for a shareable link."
            onChange={event => setEmail(event.target.value)} />
          <TextField select label="Optional profile claim" value={profileId} disabled={busy}
            slotProps={{ select: { displayEmpty: true }, inputLabel: { shrink: true } }}
            onChange={event => setProfileId(event.target.value)}>
            <MenuItem value="">Membership only</MenuItem>
            {profiles.filter(profile => profile.isAccountless).map(profile =>
              <MenuItem key={profile.id} value={profile.id}>{profile.displayName} ({profile.id})</MenuItem>)}
          </TextField>
          <Typography>A profile is linked only if the recipient requests it and a manager explicitly verifies and approves the claim.</Typography>
          <Button type="submit" disabled={busy}>Create local invitation</Button>
        </Stack>
        {link && <TextField label="Single-use invitation link" value={link}
          slotProps={{ input: { readOnly: true } }} helperText="Shown in memory only. Do not put this link in logs." />}
        <Typography component="h3" variant="h6">Pending membership and profile requests</Typography>
        {management.requests.length === 0 && <Typography>No pending requests.</Typography>}
        {management.requests.map(request => {
          const profileId = request.profileId
          const profileVersion = request.profileVersion
          const isVerified = verified.some(item => item.requestId === request.id
            && item.profileId === profileId && item.profileVersion === profileVersion)
          return <Stack key={request.id} spacing={1}>
          <Typography sx={{ overflowWrap: 'anywhere' }}>Request {request.id} | Account {request.applicantAccountId}</Typography>
          <Typography sx={{ overflowWrap: 'anywhere' }}>{request.profileName
            ? `Claim profile: ${request.profileName} (${profileId}, version ${profileVersion})`
            : 'Membership only; no profile history'}</Typography>
          {request.profileName && <FormControlLabel label={`I verified the identity for ${request.profileName}`}
            control={<Checkbox checked={isVerified} disabled={busy || !profileId || profileVersion == null}
              onChange={event => setVerified(previous => {
                const remaining = previous.filter(item => item.requestId !== request.id)
                return event.target.checked && profileId && profileVersion != null
                  ? [...remaining, { requestId: request.id, profileId, profileVersion }] : remaining
              })} />} />}
          <Stack direction="row" spacing={1}>
            {[true, false].map(approve => <Button key={String(approve)}
              disabled={busy || (approve && !!request.profileName && !isVerified)}
              onClick={() => void perform(async () => {
                await invitationRequest(session, `${path}/requests/${request.id}/decision`, 'POST', {
                  approve, identityVerified: isVerified,
                  profileId: approve && isVerified ? profileId : null,
                  profileVersion: approve && isVerified ? profileVersion : null,
                }, cancellation.current?.signal)
                if (mounted.current) setNotice(approve ? 'Request approved.' : 'Request rejected.')
              })}>{approve ? 'Approve request' : 'Reject request'}</Button>)}
          </Stack>
        </Stack>})}
        <Typography component="h3" variant="h6">Invitation lifecycle</Typography>
        <Typography>If a mailbox proof expires, revoke its original invitation using the ID from the
          captured invitation message, then create a replacement. Ask the recipient to accept the
          replacement and use its new proof; never request their secret.</Typography>
        {management.invitations.map(invitation => <Stack key={invitation.id} spacing={1}>
          <Typography sx={{ overflowWrap: 'anywhere' }}>
            {invitation.isEmail ? 'Synthetic email' : 'Shareable link'} | {invitation.id} |
            {invitation.isRevoked ? ' Revoked' : invitation.isConsumed ? ' Used' : ` Expires ${new Date(invitation.expiresAt).toLocaleString()}`}
          </Typography>
          {!invitation.isRevoked && <Button disabled={busy} onClick={() => void perform(async () => {
            await invitationRequest(session, `${path}/${invitation.id}`, 'DELETE', undefined, cancellation.current?.signal)
            if (mounted.current) { setLink(''); setNotice('Invitation revoked. Pending acceptance is blocked.') }
          })}>Revoke invitation</Button>}
        </Stack>)}
      </>}
    </Stack>
  </Paper>
}
