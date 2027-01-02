import { useEffect, useRef, useState } from 'react'
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'

type Game = components['schemas']['GameView']

type ReversalLedger = components['schemas']['ReversalLedger']
type ReversalRequest = components['schemas']['ReversalRequest']
type ReversalReceipt = components['schemas']['ReversalReceipt']
type Pending = { key: string; body: ReversalRequest; entryType: string }

function formatEntryAmount(amount: number, currencyCode: string, hasHalfMinorUnit: boolean) {
  const decimals = hasHalfMinorUnit ? 3 : 2
  const halfAdjusted = hasHalfMinorUnit ? amount / 100 + 0.005 : amount / 100
  return `${halfAdjusted.toFixed(decimals)} ${currencyCode}`
}

class HistoryUnavailable extends Error {}
class Rejected extends Error {}
class StaleVersion extends Rejected {}
class StaleUncommitted extends StaleVersion {}

function restore(scope: string): Pending | undefined {
  const raw = localStorage.getItem(scope)
  if (raw === null) return
  const saved = JSON.parse(raw)
  const body = saved?.body
  if (typeof saved?.key !== 'string' || !saved.key
      || typeof saved.entryType !== 'string' || !saved.entryType
      || typeof body?.participantId !== 'string' || !body.participantId
      || typeof body.originalEntryId !== 'string' || !body.originalEntryId
      || !Number.isSafeInteger(body.expectedVersion) || body.expectedVersion <= 0
      || typeof body.reason !== 'string' || !body.reason.trim() || body.reason.trim().length > 500)
    throw new Error('Invalid saved reversal')
  return saved
}

async function send<T>(
  session: AuthSession,
  url: string,
  method = 'GET',
  body?: object,
  key?: string,
  beforeSend?: () => void,
): Promise<T> {
  const token = await session.getAccessToken()
  beforeSend?.()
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
      const problem = await response.json().catch(() => null)
      if (problem?.type === 'urn:poker-ai:reversal:stale-uncommitted')
        throw new StaleUncommitted('The saved reversal was not recorded. Review the current entry.')
      throw new StaleVersion('Game changed. Refresh and reconfirm this reversal.')
    }
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Rejected(problem?.errors?.reversals?.[0] ?? 'Check the reversal values.')
    }
    if (response.status === 404 && method === 'GET' && url.endsWith('/reversals'))
      throw new HistoryUnavailable()
    if ([401, 403, 404].includes(response.status))
      throw new Rejected('Reversal access unavailable.')
    throw new Error('Reversal service unavailable.')
  }
  return response.json()
}

export function ReversalsPanel({ game, session, onGame, onExpenseReversed, onReversed, onAvailabilityChange }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
  onAvailabilityChange?: (available: boolean) => void
  onExpenseReversed?: (version: number) => void
  onReversed?: (version: number) => void
}) {
  const url = `/api/v1/groups/${game.groupId}/games/${game.id}/reversals`
  const actor = session.accountKey
  const scope = 'poker.pending-reversal:' + JSON.stringify([actor, game.groupId, game.id])
  const [ledger, setLedger] = useState<ReversalLedger>()
  const [loadingError, setLoadingError] = useState(false)
  const [gameRefreshError, setGameRefreshError] = useState(false)
  const [reload, setReload] = useState(0)
  const [participantId, setParticipantId] = useState('')
  const [entryId, setEntryId] = useState('')
  const [reason, setReason] = useState('')
  const [reasonVersion, setReasonVersion] = useState<number>()
  const [saving, setSaving] = useState(false)
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const [pending, setPending] = useState<Pending | null | undefined>(() => {
    try { return actor ? restore(scope) : null } catch { return null }
  })
  const [refreshing, setRefreshing] = useState(false)
  const submitting = useRef(false)
  const mounted = useRef(false)
  const queued = useRef<AbortController | null>(null)

  useEffect(() => {
    mounted.current = true
    return () => {
      mounted.current = false
      queued.current?.abort()
    }
  }, [])

  useEffect(() => {
    function sync(event: StorageEvent) {
      if (event.key === scope) {
        try { setPending(restore(scope)) } catch { setPending(null) }
      }
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [scope])

  useEffect(() => {
    let active = true
    setLoadingError(false)
    setRefreshing(true)
    send<ReversalLedger>(session, url).then(value => {
      if (active) {
        setLedger(value)
        setEntryId('')
        setReason('')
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
    const controller = new AbortController()
    queued.current = controller
    try {
      if (!actor || session.accountKey !== actor)
        throw new Rejected('Sign in again before recording a reversal.')
      if (!navigator.locks)
        throw new Rejected('Cannot save retry details. No reversal was sent.')
      const ensureInitiatingActor = () => {
        if (!mounted.current || !actor || session.accountKey !== actor)
          throw new Rejected('Sign in again before recording a reversal.')
      }
      const receipt = await navigator.locks.request(scope, { signal: controller.signal }, async () => {
        ensureInitiatingActor()
        let alreadySaved = false
        try {
          const saved = restore(scope)
          if (saved && saved.key !== command.key) {
            setPending(saved)
            throw new Rejected('Resolve the previous reversal first.')
          }
          if (!saved && pending) {
            setPending(undefined)
            throw new Rejected('This reversal was resolved in another tab. Refresh the history.')
          }
          alreadySaved = !!saved
          if (!saved) localStorage.setItem(scope, JSON.stringify(command))
        } catch (failure) {
          if (failure instanceof Rejected) throw failure
          throw new Rejected('Cannot save retry details. No reversal was sent.')
        }
        if (mounted.current) setPending(command)

        function clearPending() {
          if (restore(scope)?.key === command.key) localStorage.removeItem(scope)
          if (mounted.current) setPending(restore(scope))
        }

        try {
          const result = await send<ReversalReceipt>(
            session, url, 'POST', command.body, command.key, ensureInitiatingActor)
          const version = Number(result.version)
          if (!Number.isSafeInteger(version) || version !== Number(command.body.expectedVersion) + 1)
            throw new Error('Invalid reversal receipt. Retry the saved request before continuing.')
          onReversed?.(version)
          clearPending()
          return result
        } catch (failure) {
          if (failure instanceof StaleUncommitted || (failure instanceof Rejected && !alreadySaved))
            clearPending()
          throw failure
        }
      })
      if (!mounted.current) return
      if (command.entryType === 'Expense') onExpenseReversed?.(Number(receipt.version))
      setNotice('Reversal recorded. Existing draft settlement previews were invalidated.')
      setEntryId('')
      setReason('')
      setLedger(previous => previous ? { ...previous, version: receipt.version } : previous)
      setReload(value => value + 1)
      try {
        const updated = await send<Game>(session, `/api/v1/groups/${game.groupId}/games/${game.id}`)
        if (mounted.current) {
          onGame(updated)
          setGameRefreshError(false)
        }
      } catch {
        if (mounted.current) {
          setGameRefreshError(true)
          setNotice('Reversal recorded, but the game refresh failed. Reload before continuing.')
        }
      }
    } catch (failure) {
      if (!mounted.current) return
      if (failure instanceof StaleVersion) {
        setError('Game changed. Review the refreshed reversal history before reconfirming.')
        setReload(value => value + 1)
        try {
          const updated = await send<Game>(session, `/api/v1/groups/${game.groupId}/games/${game.id}`)
          if (mounted.current) {
            onGame(updated)
            setGameRefreshError(false)
            setError('Game refreshed. Review the current entry and reconfirm.')
          }
        } catch {
          if (mounted.current) {
            setGameRefreshError(true)
            setError('The write conflicted, but the game refresh failed. Reload the page before reconfirming.')
          }
        }
      } else if (failure instanceof Rejected) {
        setError(failure.message)
      } else {
        setError(failure instanceof Error ? failure.message : 'Reversal could not be recorded.')
      }
    } finally {
      if (queued.current === controller) queued.current = null
      submitting.current = false
      if (mounted.current) setSaving(false)
    }
  }

  function reverse() {
    if (refreshing || loadingError || gameRefreshError || !ledger
        || !Number.isSafeInteger(Number(ledger.version)) || Number(ledger.version) <= 0
        || Number(ledger.version) !== Number(game.rowVersion)
        || pending !== undefined) {
      setError('Refresh the reversal history and reconfirm this correction.')
      return
    }
    if (!participantId || !entryId.trim() || !reason.trim()
        || reasonVersion !== Number(ledger.version)) {
      setError('Select a participant and enter the entry ID and reversal reason.')
      return
    }
    const entry = ledger.entries.find(item =>
      item.entryId === entryId && item.participantId === participantId && item.canReverse)
    if (!entry) {
      setError('Select an entry you are permitted to reverse.')
      return
    }
    submit({
      key: crypto.randomUUID(),
      entryType: entry.entryType,
      body: {
        participantId,
        originalEntryId: entryId.trim(),
        expectedVersion: Number(ledger.version),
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
          {' · by '}{reversal.actorAccountId}
        </Typography>
      ))}
      {pending === null && <Alert severity="error">
        Saved retry details are unavailable or invalid. Do not create another reversal; resolve the saved request first.
      </Alert>}
      {ledger && ledger.canReverse && <>
        <TextField select label="Participant" value={participantId} disabled={saving || pending !== undefined}
          onChange={event => {
            if (event.target.value !== participantId) {
              setParticipantId(event.target.value)
              setEntryId('')
              setReason('')
            }
          }}>
          {game.participants.map(participant => (
            <MenuItem key={participant.id} value={participant.id}>{participant.displayName}</MenuItem>
          ))}
        </TextField>
        <TextField select label="Original entry" value={entryId} onChange={event => {
          if (event.target.value !== entryId) {
            setEntryId(event.target.value)
            setReason('')
          }
        }}
          disabled={!participantId || saving || pending !== undefined}>
          {ledger.entries.filter(entry => entry.participantId === participantId && entry.canReverse).map(entry => {
            const participant = game.participants.find(person => person.id === entry.participantId)
            const detail = entry.entryType === 'BuyIn'
              ? `${formatEntryAmount(Number(entry.minorUnitAmount), game.currencyCode, entry.hasHalfMinorUnit)}, ${entry.pointQuantity} points`
              : entry.entryType === 'Expense'
                ? formatEntryAmount(Number(entry.minorUnitAmount), game.currencyCode, entry.hasHalfMinorUnit)
                : `${entry.pointQuantity} points`
            return <MenuItem key={entry.entryId} value={entry.entryId}>
              {new Date(entry.recordedAt).toLocaleString()} · {participant?.displayName ?? 'Participant'} · {entry.entryType} · {detail}
            </MenuItem>
          })}
        </TextField>
        <TextField label="Reason"
          value={reasonVersion === Number(game.rowVersion) && reasonVersion === Number(ledger.version) ? reason : ''}
          disabled={saving || pending !== undefined}
          onChange={event => {
            setReason(event.target.value)
            setReasonVersion(Number(ledger.version))
          }} />
        <Button variant="outlined" disabled={saving || refreshing || loadingError || gameRefreshError || pending !== undefined
          || !Number.isSafeInteger(Number(ledger.version)) || Number(ledger.version) <= 0
          || Number(ledger.version) !== Number(game.rowVersion)}
          onClick={reverse}>Reverse entry</Button>
      </>}
      {pending && <Alert severity="warning" action={<Button disabled={saving} onClick={() => submit(pending)}>Retry same reversal</Button>}>
        The reversal may have been saved. Retry with the same key to confirm.
      </Alert>}
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
    </Stack>
  )
}
