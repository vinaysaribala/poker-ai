import { useEffect, useRef, useState } from 'react'
import { Alert, Button, FormControl, FormControlLabel, MenuItem, Radio, RadioGroup, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import {
  convertExactUnitsToPoints,
  formatPointEquivalent,
  validateReturnUnits,
  validateWholePoints,
} from '../utils/financialPrecision'

type Game = components['schemas']['GameView']
type ReturnRequest = components['schemas']['ReturnRequest']
type ReturnLedger = components['schemas']['ReturnLedger']
type ReturnReceipt = components['schemas']['ReturnReceipt']
type Pending = { key: string; body: ReturnRequest }
type Mode = 'points' | 'units'

class Rejected extends Error {}
class AccessUnavailable extends Rejected {}

function restoreReturn(scope: string): Pending | undefined {
  const raw = localStorage.getItem(scope)
  if (raw === null) return
  const command = JSON.parse(raw)
  const body = command?.body
  if (typeof command?.key !== 'string' || !command.key
      || typeof body?.participantId !== 'string'
      || !Number.isSafeInteger(body.points) || body.points < 0
      || !Number.isSafeInteger(body.expectedVersion) || body.expectedVersion <= 0) {
    throw new Error('Invalid saved return')
  }
  return command
}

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
    if (response.status === 409) throw new Rejected('Game changed. Refresh before recording this return.')
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Rejected(problem?.errors?.returns?.[0] ?? 'Check the return values.')
    }
    if ([401, 403, 404].includes(response.status)) {
      throw new AccessUnavailable('Return access unavailable. Check your permissions.')
    }
    throw new Error('Return service unavailable.')
  }
  return response.json()
}

export function ReturnsPanel({ game, session, onGame }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
}) {
  const gameUrl = '/api/v1/groups/' + game.groupId + '/games/' + game.id
  const url = gameUrl + '/returns'
  const pointsPerBuyIn = Number(game.pointsPerBuyIn)
  const actor = session.accountKey
  const scope = 'poker.pending-return:' + JSON.stringify([actor, game.groupId, game.id])
  const [ledger, setLedger] = useState<ReturnLedger>()
  const [loadingError, setLoadingError] = useState(false)
  const [reload, setReload] = useState(0)
  const [form, setForm] = useState({
    participantId: '',
    pointsValue: '',
    unitsValue: '',
    unitsEdited: false,
    purpose: '',
  })
  const selectedParticipant = form.participantId
  const pointsValue = form.pointsValue
  const unitsValue = form.unitsValue
  const unitsEdited = form.unitsEdited
  const [mode, setMode] = useState<Mode>('points')
  const [pending, setPending] = useState<Pending | null | undefined>(() => {
    try { return actor ? restoreReturn(scope) : null } catch { return null }
  })
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const mounted = useRef(false)
  const sending = useRef(false)

  useEffect(() => {
    function sync(event: StorageEvent) {
      if (actor && event.key === scope) {
        try { setPending(restoreReturn(scope)) } catch { setPending(null) }
      }
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [actor, scope])

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
  }, [])

  useEffect(() => {
    let active = true
    void send<ReturnLedger>(session, url).then(data => {
      if (!active) return
      setLoadingError(false)
      setLedger(data)
      setForm(previous => {
        const participantId = data.totals.some(total => total.participantId === previous.participantId)
          ? previous.participantId : data.totals[0]?.participantId ?? ''
        return participantId === previous.participantId
          ? previous
          : { participantId, pointsValue: '', unitsValue: '', unitsEdited: false, purpose: '' }
      })
    }).catch(() => { if (active) setLoadingError(true) })
    return () => { active = false }
  }, [session, url, game.rowVersion, reload])

  async function save(action: () => Promise<string>) {
    if (sending.current) return
    sending.current = true
    setSaving(true)
    setError('')
    setNotice('')
    try {
      const message = await action()
      if (mounted.current) setNotice(message)
    } catch (failure) {
      if (mounted.current) {
        setError(failure instanceof Rejected ? failure.message : 'Could not confirm the return. Check the latest totals.')
      }
    } finally {
      try {
        if (mounted.current) onGame(await send<Game>(session, gameUrl))
      } catch {
        if (mounted.current) setLoadingError(true)
      }
      setReload(value => value + 1)
      sending.current = false
      setSaving(false)
    }
  }

  function submit(command: Pending) {
    void save(async () => {
      if (!actor || session.accountKey !== actor) {
        throw new Rejected('Sign in again before recording a return.')
      }
      try {
        await navigator.locks.request(scope, () => {
          const saved = restoreReturn(scope)
          if (saved && saved.key !== command.key) {
            setPending(saved)
            throw new Rejected('Confirm the previous return first.')
          }
          if (!saved && pending) {
            setPending(undefined)
            throw new Rejected('This return was resolved in another tab. Refresh the latest totals.')
          }
          if (!saved) localStorage.setItem(scope, JSON.stringify(command))
        })
      } catch (failure) {
        if (failure instanceof Rejected) throw failure
        throw new Rejected('Cannot save retry details. No return was sent.')
      }
      setPending(command)

      async function clearReturn() {
        await navigator.locks.request(scope, () => {
          if (restoreReturn(scope)?.key === command.key) localStorage.removeItem(scope)
          setPending(restoreReturn(scope))
        })
      }

      try {
        const receipt = await send<ReturnReceipt>(session, url, 'POST', command.body, command.key)
        await clearReturn()
        setForm(previous => ({ ...previous, pointsValue: '', unitsValue: '', unitsEdited: false, purpose: '' }))
        return `Recorded ${receipt.points} points · ${receipt.isApproximate ? '≈' : ''}${receipt.buyInUnits} buy-ins`
      } catch (failure) {
        if (failure instanceof Rejected && !(pending && failure instanceof AccessUnavailable)) {
          await clearReturn()
        }
        throw failure
      }
    })
  }

  const validation = mode === 'points'
    ? validateWholePoints(pointsValue)
    : unitsEdited
      ? validateReturnUnits(unitsValue, pointsPerBuyIn)
      : validateWholePoints(pointsValue)
  const exactPoints = mode === 'points'
    ? pointsValue
    : unitsEdited
      ? convertExactUnitsToPoints(unitsValue, pointsPerBuyIn)
      : pointsValue
  const selectedTotal = ledger?.totals.find(total => total.participantId === selectedParticipant)
  const equivalent = mode === 'points'
    ? formatPointEquivalent(pointsValue, pointsPerBuyIn)
    : unitsEdited
      ? null
      : formatPointEquivalent(pointsValue, pointsPerBuyIn)
  const disabled = saving || pending !== undefined

  return (
    <Stack spacing={1.5} sx={{ mt: 2 }}>
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
      {pending === null && <Alert severity="warning">Cannot verify saved returns. Check your session and browser storage.</Alert>}
      {pending && !saving && !loadingError && ledger?.canRecord && <Alert severity="warning" action={
        <Button onClick={() => submit(pending)}>Retry same return</Button>
      }>The return may have been saved. Retry with the same key to confirm.</Alert>}
      {loadingError && <Alert severity="warning">Return totals unavailable.</Alert>}
      {ledger && !loadingError && <>
        <Typography component="h4" variant="h6">Returns</Typography>
        {ledger.totals.map(total => {
          const person = game.participants.find(participant => participant.id === total.participantId)
          if (!person) return null
          const shown = formatPointEquivalent(String(total.points), pointsPerBuyIn)
          return <Typography key={total.participantId}>
            <strong>{person.displayName}</strong> · {total.hasRecordedReturn
              ? `${total.points} points returned · ${shown || total.buyInUnits} buy-ins`
              : 'Return not recorded'}
          </Typography>
        })}
        {ledger.canRecord && ledger.totals.length > 0 && <>
          <TextField
            select
            size="small"
            label="Participant"
            value={selectedParticipant}
            onChange={event => {
              const next = event.target.value
              if (next !== selectedParticipant) {
                setForm(previous => ({
                  ...previous,
                  participantId: next,
                  pointsValue: '',
                  unitsValue: '',
                  unitsEdited: false,
                  purpose: '',
                }))
                setError('')
              }
            }}
          >
            {ledger.totals.map(total => {
              const person = game.participants.find(participant => participant.id === total.participantId)
              return person && <MenuItem key={total.participantId} value={total.participantId}>{person.displayName}</MenuItem>
            })}
          </TextField>
          <TextField
            select
            size="small"
            label="Return purpose"
            value={form.purpose}
            onChange={event => setForm(previous => ({ ...previous, purpose: event.target.value }))}
            helperText="Recording an early return does not apply the participant transition."
          >
            <MenuItem value="EarlyDeparture">Early departure</MenuItem>
            <MenuItem value="Other">Other return</MenuItem>
          </TextField>
          <FormControl>
            <RadioGroup row value={mode} onChange={event => {
              const next = event.target.value as Mode
              if (next === mode) return
              if (next === 'units') {
                if (pointsValue.trim() === '') {
                  setForm(previous => ({ ...previous, unitsValue: '', unitsEdited: false }))
                } else if (!validateWholePoints(pointsValue).valid) {
                  setError('Correct or discard the points value before switching units.')
                  return
                } else {
                  setForm(previous => ({
                    ...previous,
                    unitsValue: formatPointEquivalent(pointsValue, pointsPerBuyIn).replace('≈', ''),
                    unitsEdited: false,
                  }))
                }
              } else if (unitsEdited) {
                if (unitsValue.trim() === '') {
                  setForm(previous => ({ ...previous, pointsValue: '' }))
                } else {
                  const converted = convertExactUnitsToPoints(unitsValue, pointsPerBuyIn)
                  if (converted === null) {
                    setError('This unit value is inexact. Correct it or switch back to whole points.')
                    return
                  }
                  setForm(previous => ({ ...previous, pointsValue: converted }))
                }
              }
              setMode(next)
              setError('')
            }}>
              <FormControlLabel value="points" control={<Radio />} label="Whole points" />
              <FormControlLabel value="units" control={<Radio />} label="Buy-in units" />
            </RadioGroup>
          </FormControl>
          <TextField
            size="small"
            label={mode === 'points' ? 'Returned points' : 'Returned buy-in units'}
            value={mode === 'points' ? pointsValue : unitsValue}
            error={!validation.valid}
            helperText={mode === 'points'
              ? 'Enter zero explicitly when no points were returned; blank means not recorded. Maximum: 100,000,000,000.'
              : `${game.pointsPerBuyIn} points per buy-in. Enter zero explicitly; blank means not recorded. Manual units must convert exactly.`}
            onChange={event => {
              setForm(previous => mode === 'points'
                ? { ...previous, pointsValue: event.target.value }
                : { ...previous, unitsValue: event.target.value, unitsEdited: true })
              setError('')
            }}
          />
          {equivalent?.startsWith('≈') && <Alert severity="info">
            Approximate buy-in display only; saving retains the exact whole points.
          </Alert>}
          {validation.valid && <Typography variant="caption">{validation.message}</Typography>}
          <Button
            variant="contained"
            disabled={disabled || !validation.valid || exactPoints === null || !selectedTotal || !form.purpose}
            onClick={() => {
              if (!selectedTotal || exactPoints === null) return
              submit({
                key: crypto.randomUUID(),
                body: {
                  participantId: selectedParticipant,
                  points: Number(exactPoints),
                  buyInUnits: null,
                  expectedVersion: game.rowVersion,
                  purpose: form.purpose,
                },
              })
            }}
          >
            Record return
          </Button>
        </>}
      </>}
    </Stack>
  )
}
