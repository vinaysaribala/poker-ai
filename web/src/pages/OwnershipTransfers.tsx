import { useEffect, useRef, useState } from 'react'
import { Alert, Button, Checkbox, FormControlLabel, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { invitationRequest } from './invitationsApi'

type TransferList = components['schemas']['OwnershipTransferList']
type Transfer = components['schemas']['OwnershipTransferView']

function TransferRequest({ transfer, accountId, canCancel, busy, decide, cancel }: {
  transfer: Transfer
  accountId: string
  canCancel: boolean
  busy: boolean
  decide: (accept: boolean) => void
  cancel: () => void
}) {
  const [confirmed, setConfirmed] = useState(false)
  return <Stack spacing={1}>
    <Typography sx={{ overflowWrap: 'anywhere' }}>Recipient account {transfer.recipientAccountId}</Typography>
    <Typography>Expires {new Date(transfer.expiresAt).toLocaleString()}</Typography>
    {transfer.recipientAccountId === accountId && <>
      <FormControlLabel control={<Checkbox checked={confirmed} disabled={busy}
        onChange={event => setConfirmed(event.target.checked)} />}
        label="I accept ownership of this group" />
      <Button disabled={busy || !confirmed} onClick={() => decide(true)}>Accept ownership</Button>
      <Button disabled={busy} onClick={() => decide(false)}>Decline ownership</Button>
    </>}
    {canCancel && <Button disabled={busy} onClick={cancel}>Cancel ownership request</Button>}
  </Stack>
}

export function OwnershipTransfers({ session, groupId, isOwner, onAccepted }: {
  session: AuthSession
  groupId: string
  isOwner: boolean
  onAccepted: () => void
}) {
  const [data, setData] = useState<TransferList>()
  const [recipient, setRecipient] = useState('')
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const active = useRef<AbortController | null>(null)
  const path = `/api/v1/groups/${groupId}/ownership-transfers`

  useEffect(() => () => { active.current?.abort() }, [])

  function run(action?: (signal: AbortSignal) => Promise<string>, accepted = false) {
    if (active.current) return
    const controller = new AbortController()
    active.current = controller
    setBusy(true)
    setError('')
    setNotice('')
    void (async () => {
      try {
        const message = action ? await action(controller.signal) : ''
        if (controller.signal.aborted) return
        if (accepted) {
          onAccepted()
          return
        }
        const next = await invitationRequest<TransferList>(session, path + '/', 'GET', undefined, controller.signal)
        if (!controller.signal.aborted) {
          setData(next)
          setRecipient('')
          setNotice(message)
        }
      } catch (failure) {
        if (!controller.signal.aborted) {
          setData(undefined)
          setError(failure instanceof Error ? failure.message : 'Ownership transfer failed.')
        }
      } finally {
        if (!controller.signal.aborted) setBusy(false)
        if (active.current === controller) active.current = null
      }
    })()
  }

  return <Paper sx={{ p: 3 }}>
    <Stack spacing={2}>
      <Typography component="h2" variant="h2">Ownership transfers</Typography>
      <Typography>Local synthetic testing only. Requests expire after 24 hours; the recipient must accept.
        The previous owner becomes a Player.</Typography>
      <Button disabled={busy} onClick={() => run()}>{data ? 'Refresh ownership transfers' : 'Manage ownership transfers'}</Button>
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
      {data && <>
        {data.candidates.length > 0 && <>
          <TextField select label="Registered recipient" value={recipient} disabled={busy}
            onChange={event => setRecipient(event.target.value)}>
            {data.candidates.map(candidate => <MenuItem key={candidate.accountId} value={candidate.accountId}
              sx={{ whiteSpace: 'normal', overflowWrap: 'anywhere' }}>
              {candidate.profileName || 'Registered member'} ({candidate.accountId})
            </MenuItem>)}
          </TextField>
          <Button disabled={busy || !recipient} onClick={() => run(async signal => {
            await invitationRequest(session, path + '/', 'POST', { recipientAccountId: recipient }, signal)
            return 'Ownership transfer requested.'
          })}>Request ownership transfer</Button>
        </>}
        {data.requests.length === 0 && <Typography>No pending ownership transfers.</Typography>}
        {data.requests.map(transfer => <TransferRequest key={transfer.id} transfer={transfer}
          accountId={data.currentAccountId} busy={busy}
          canCancel={isOwner || transfer.initiatorAccountId === data.currentAccountId}
          decide={accept => run(async signal => {
            await invitationRequest(session, `${path}/${transfer.id}/decision`, 'POST', { accept }, signal)
            return accept ? 'Ownership accepted.' : 'Ownership declined.'
          }, accept)}
          cancel={() => run(async signal => {
            await invitationRequest(session, `${path}/${transfer.id}`, 'DELETE', undefined, signal)
            return 'Ownership request cancelled.'
          })} />)}
      </>}
    </Stack>
  </Paper>
}
