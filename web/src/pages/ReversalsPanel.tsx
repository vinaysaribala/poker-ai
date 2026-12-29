import { useEffect, useRef, useState } from 'react'
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'

type Game = components['schemas']['GameView']

type ReversalLedger = {
  version: number
  canReverse: boolean
  entries: Array<{
    entryId: string
    participantId: string
    entryType: string
    pointQuantity: number
    minorUnitAmount: number
    hasHalfMinorUnit: boolean
    recordedAt: string
  }>
  reversals: Array<{
    originalEntryId: string
    reversalEntryId: string
    originalEntryType: string
    reason: string
  }>
}

type ReversalRequest = {
  participantId: string
  originalEntryId: string
  expectedVersion: number
  reason: string
}

type Pending = { key: string; body: ReversalRequest }

function formatEntryAmount(amount: number, currencyCode: string, hasHalfMinorUnit: boolean) {
  const decimals = hasHalfMinorUnit ? 3 : 2
  const halfAdjusted = hasHalfMinorUnit ? amount / 100 + 0.005 : amount / 100
  return `${halfAdjusted.toFixed(decimals)} ${currencyCode}`
}

class HistoryUnavailable extends Error {}

async function send<T>(
  session: AuthSession,
  url: string,
  method = 'GET',
  body?: object,
  key?: string,
): Promise<T> {
  const token = await session.getAccessToken()
  const response = await fetch(url, {
    method,
    headers: {
      Authorization: 'Bearer ' + token,
      ...(key ? { 'Idempotency-Key': key } : {}),
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!response.ok) {
    if (response.status === 409) {
      const conflict = new Error('Game changed. Refresh and reconfirm this reversal.')
      ;(conflict as Error & { conflict: true }).conflict = true
      throw conflict
    }
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      const definite = new Error(problem?.errors?.reversals?.[0] ?? 'Check the reversal values.')
      ;(definite as Error & { definite: true }).definite = true
      throw definite
    }
    if (response.status === 404 && method === 'GET' && url.endsWith('/reversals'))
      throw new HistoryUnavailable()
    if ([401, 403, 404].includes(response.status)) {
      const definite = new Error('Reversal access unavailable.')
      ;(definite as Error & { definite: true }).definite = true
      throw definite
    }
    const uncertain = new Error('Reversal service unavailable.')
    ;(uncertain as Error & { uncertain: true }).uncertain = true
    throw uncertain
  }
  return response.json()
}

export function ReversalsPanel({ game, session, onGame, onExpenseReversed, onAvailabilityChange }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
  onAvailabilityChange?: (available: boolean) => void
  onExpenseReversed?: (version: number) => void
}) {
  const url = `/api/v1/groups/${game.groupId}/games/${game.id}/reversals`
  const [ledger, setLedger] = useState<ReversalLedger>()
  const [loadingError, setLoadingError] = useState(false)
  const [reload, setReload] = useState(0)
  const [participantId, setParticipantId] = useState('')
  const [entryId, setEntryId] = useState('')
  const [reason, setReason] = useState('')
  const [saving, setSaving] = useState(false)
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const [pending, setPending] = useState<Pending | null>(null)
  const [refreshing, setRefreshing] = useState(false)
  const submitting = useRef(false)

  useEffect(() => {
    let active = true
    setLoadingError(false)
    setRefreshing(true)
    send<ReversalLedger>(session, url).then(value => {
      if (active) {
        setLedger(value)
        setEntryId('')
        onAvailabilityChange?.(true)
      }
    }).catch(failure => {
      if (!active) return
      const unavailable = failure instanceof HistoryUnavailable
      setLedger(undefined)
      setLoadingError(!unavailable)
      onAvailabilityChange?.(!unavailable)
    }).finally(() => {
      if (active) setRefreshing(false)
    })
    return () => { active = false }
  }, [session, url, reload, game.rowVersion, onAvailabilityChange])

  async function submit(command: Pending) {
    if (submitting.current) return
    submitting.current = true
    setSaving(true)
    setError('')
    try {
      const receipt = await send<{ version: number }>(session, url, 'POST', command.body, command.key)
      if (ledger?.entries.some(entry => entry.entryId === command.body.originalEntryId && entry.entryType === 'Expense')) {
        onExpenseReversed?.(receipt.version)
      }
      setNotice('Reversal recorded. Existing draft settlement previews were invalidated.')
      setPending(null)
      setEntryId('')
      setReason('')
      setLedger(previous => previous ? { ...previous, version: receipt.version } : previous)
      setReload(value => value + 1)
      try {
        const updated = await send<Game>(session, `/api/v1/groups/${game.groupId}/games/${game.id}`)
        onGame(updated)
      } catch {
        setNotice('Reversal recorded. The game refresh will continue in the background.')
      }
    } catch (failure) {
      const conflict = failure instanceof Error && 'conflict' in failure
      if (conflict) {
        setPending(null)
        setError('Game changed. Review the refreshed reversal history before reconfirming.')
        setReload(value => value + 1)
        try {
          const updated = await send<Game>(session, `/api/v1/groups/${game.groupId}/games/${game.id}`)
          onGame(updated)
          setError('Game refreshed. Review the current entry and reconfirm.')
        } catch {
          setLoadingError(true)
          setError('The write conflicted, but the game refresh failed. Reload the page before reconfirming.')
        }
      } else if (failure instanceof Error && 'definite' in failure) {
        setPending(null)
        setError(failure.message)
      } else {
        setPending(command)
        setError(failure instanceof Error ? failure.message : 'Reversal could not be recorded.')
      }
    } finally {
      submitting.current = false
      setSaving(false)
    }
  }

  function reverse() {
    if (refreshing || loadingError || !ledger || ledger.version !== game.rowVersion) {
      setError('Refresh the reversal history and reconfirm this correction.')
      return
    }
    if (!participantId || !entryId.trim() || !reason.trim()) {
      setError('Select a participant and enter the entry ID and reversal reason.')
      return
    }
    if (!ledger) return
    submit({
      key: crypto.randomUUID(),
      body: {
        participantId,
        originalEntryId: entryId.trim(),
        expectedVersion: ledger.version,
        reason: reason.trim(),
      },
    })
  }

  return (
    <Stack spacing={1.5} sx={{ mt: 2 }}>
      <Typography variant="h6">Transaction reversals</Typography>
      {loadingError && <Alert severity="warning">Reversal history could not be loaded.</Alert>}
      {ledger && ledger.reversals.map(reversal => (
        <Typography key={reversal.reversalEntryId}>
          Reversed {reversal.originalEntryType.toLowerCase()} entry {reversal.originalEntryId}: {reversal.reason}
        </Typography>
      ))}
      {ledger && ledger.canReverse && <>
        <TextField select label="Participant" value={participantId} onChange={event => setParticipantId(event.target.value)}>
          {game.participants.map(participant => (
            <MenuItem key={participant.id} value={participant.id}>{participant.displayName}</MenuItem>
          ))}
        </TextField>
        <TextField select label="Original entry" value={entryId} onChange={event => setEntryId(event.target.value)}
          disabled={!participantId}>
          {ledger.entries.filter(entry => entry.participantId === participantId).map(entry => {
            const participant = game.participants.find(person => person.id === entry.participantId)
            const detail = entry.entryType === 'BuyIn'
              ? `${formatEntryAmount(entry.minorUnitAmount, game.currencyCode, entry.hasHalfMinorUnit)}, ${entry.pointQuantity} points`
              : entry.entryType === 'Expense'
                ? formatEntryAmount(entry.minorUnitAmount, game.currencyCode, entry.hasHalfMinorUnit)
                : `${entry.pointQuantity} points`
            return <MenuItem key={entry.entryId} value={entry.entryId}>
              {new Date(entry.recordedAt).toLocaleString()} · {participant?.displayName ?? 'Participant'} · {entry.entryType} · {detail}
            </MenuItem>
          })}
        </TextField>
        <TextField label="Reason" value={reason} onChange={event => setReason(event.target.value)} />
        <Button variant="outlined" disabled={saving || refreshing || loadingError || ledger.version !== game.rowVersion}
          onClick={reverse}>Reverse entry</Button>
      </>}
      {pending && ledger?.canReverse && <Alert severity="warning" action={<Button onClick={() => submit(pending)}>Retry same reversal</Button>}>
        The reversal may have been saved. Retry with the same key to confirm.
      </Alert>}
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
    </Stack>
  )
}
