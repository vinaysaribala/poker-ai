import { useEffect, useRef, useState } from 'react'
import { Alert, Box, Button, Divider, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import { buyInHalves } from '../utils/financialPrecision'
import type { AuthSession } from '../auth/authClient'

type Game = components['schemas']['GameView']
type Ledger = components['schemas']['BuyInLedger']
type Receipt = components['schemas']['BuyInReceipt']
type Pending = { key: string; body: components['schemas']['BuyInRequest'] }

function quantity(halves: number | string) {
  const count = BigInt(halves)
  return String(count / 2n) + (count % 2n ? '.5' : '')
}

class Rejected extends Error {}
class AccessUnavailable extends Rejected {}

function restorePurchase(scope: string): Pending | undefined {
  const raw = localStorage.getItem(scope)
  if (raw === null) return
  const command = JSON.parse(raw)
  const body = command?.body
  if (typeof command?.key !== 'string' || !command.key ||
      typeof body?.participantId !== 'string' || !Number.isInteger(body.halves) ||
      !/^\d+$/.test(String(body.expectedVersion))) throw new Error('Invalid saved purchase')
  return command
}

async function send<T>(session: AuthSession, url: string, method = 'GET', body?: object, key?: string): Promise<T> {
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
    if (response.status === 409) throw new Rejected('Game changed or settings locked. Refresh before trying again.')
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Rejected(problem?.errors?.buyIn?.[0] ?? 'Check the buy-in values.')
    }
    if ([401, 403, 404].includes(response.status)) throw new AccessUnavailable('Buy-in access unavailable. Check your permissions.')
    throw new Error('Buy-in service unavailable.')
  }
  return response.json()
}

export function BuyInPanel({ game, session, onGame }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
}) {
  const gameUrl = '/api/v1/groups/' + game.groupId + '/games/' + game.id
  const url = gameUrl + '/buy-ins'
  const [ledger, setLedger] = useState<Ledger>()
  const [loadingError, setLoadingError] = useState(false)
  const [reload, setReload] = useState(0)
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const actor = session.accountKey
  const scope = 'poker.pending-buy-in:' + JSON.stringify([actor, game.groupId, game.id])
  const [pending, setPending] = useState<Pending | null | undefined>(() => {
    try { return actor ? restorePurchase(scope) : null } catch { return null }
  })
  const [saving, setSaving] = useState(false)
  const [inputs, setInputs] = useState<Record<string, string>>({})
  const mounted = useRef(false)
  const sending = useRef(false)

  useEffect(() => {
    function sync(event: StorageEvent) {
      if (actor && event.key === scope) {
        try { setPending(restorePurchase(scope)) } catch { setPending(null) }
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
    void send<Ledger>(session, url).then(data => {
      if (!active) return
      setLoadingError(false)
      setLedger(data)
    }).catch(() => { if (active) setLoadingError(true) })
    return () => { active = false }
  }, [session, url, game.rowVersion, reload])

  async function save(action: () => Promise<string>) {
    if (sending.current) return
    sending.current = true
    setSaving(true)
    setNotice('')
    setError('')
    try {
      const message = await action()
      if (!mounted.current) return
      setNotice(message)
    } catch (failure) {
      setError(failure instanceof Rejected ? failure.message : 'Could not confirm the result. Check the latest totals.')
    } finally {
      try {
        if (mounted.current) {
          const current = await send<Game>(session, gameUrl)
          if (mounted.current) onGame(current)
        }
      } catch {
        setLoadingError(true)
      }
      setReload(value => value + 1)
      sending.current = false
      setSaving(false)
    }
  }

  function submit(command: Pending) {
    void save(async () => {
      if (!actor || session.accountKey !== actor) throw new Rejected('Sign in again before recording a purchase.')
      // Persist before dispatch, including when navigation interrupts the first response.
      try {
        await navigator.locks.request(scope, () => {
          const saved = restorePurchase(scope)
          if (saved && saved.key !== command.key) {
            setPending(saved)
            throw new Rejected('Confirm the previous purchase first.')
          }
          if (!saved && pending) {
            setPending(undefined)
            throw new Rejected('This purchase was resolved in another tab. Check the latest totals.')
          }
          if (!saved) localStorage.setItem(scope, JSON.stringify(command))
        })
      } catch (failure) {
        if (failure instanceof Rejected) throw failure
        throw new Rejected('Cannot save retry details. No purchase was sent.')
      }
      setPending(command)
      async function clearPurchase() {
        await navigator.locks.request(scope, () => {
          if (restorePurchase(scope)?.key === command.key) localStorage.removeItem(scope)
          setPending(restorePurchase(scope))
        })
      }
      let receipt: Receipt
      try {
        receipt = await send<Receipt>(session, url, 'POST', command.body, command.key)
      } catch (failure) {
        // A denied replay cannot establish whether the earlier attempt committed.
        if (failure instanceof Rejected && !(pending && failure instanceof AccessUnavailable)) await clearPurchase()
        throw failure
      }
      await clearPurchase()
      setInputs(previous => ({ ...previous, [receipt.participantId]: '1' }))
      return 'Recorded ' + receipt.points + ' points · ' + receipt.currency + ' ' + receipt.amount
    })
  }

  function buy(participantId: string, text: string) {
    const halves = buyInHalves(text, 2000)
    if (!halves) {
      setNotice('')
      setError('Enter 0.5 to 1,000 buy-ins in half increments.')
      return
    }
    const total = ledger?.totals.find(item => item.participantId === participantId)
    if (!total || Number(total.halves) + halves > Number(ledger?.capHalves ?? 200000)) {
      setNotice('')
      setError('This purchase exceeds the remaining player buy-in limit.')
      return
    }
    submit({ key: crypto.randomUUID(), body: { participantId, halves, expectedVersion: game.rowVersion } })
  }

  const ready = ledger && Array.isArray(ledger.totals) && ledger.version === game.rowVersion
  const disabled = saving || pending !== undefined
  return (
    <Stack spacing={1.5} sx={{ mt: 2 }}>
      {error && <Alert severity="error">{error}</Alert>}
      {notice && <Alert severity="success">{notice}</Alert>}
      {pending === null && <Alert severity="warning">Cannot verify saved purchases. Check your session and browser storage.</Alert>}
      {pending && !saving && !loadingError && ledger?.canRecord && <Alert severity="warning" action={
        <Button onClick={() => submit(pending)}>Retry same purchase</Button>
      }>The purchase may have been saved. Retry with the same key to confirm.</Alert>}
      {(loadingError || (ledger && !ready)) && <Alert severity="warning" action={
        <Button disabled={saving} onClick={() => void save(async () => '')}>Refresh</Button>
      }>Buy-in totals unavailable or out of date.</Alert>}
      {ready && !loadingError && (ledger.canConfigure || ledger.totals.length > 0) && <>
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between' }}>
          <Typography component="h4" variant="h6">Buy-ins</Typography>
          <Typography variant="body2">{ledger.capHalves == null ? 'No player cap' : 'Player cap: ' + quantity(ledger.capHalves)}</Typography>
        </Stack>
        {ledger.canConfigure && <Box component="form" key={game.rowVersion} onSubmit={event => {
          event.preventDefault()
          const fields = new FormData(event.currentTarget)
          const cap = String(fields.get('cap')).trim()
          const capHalves = cap ? buyInHalves(cap, 200000) : null
          const ratio = String(fields.get('ratio'))
          if ((cap && !capHalves) || !/^\d{1,7}$/.test(ratio)) {
            setError('Use whole points and a positive half-step cap up to 100,000.')
            return
          }
          const body: components['schemas']['BuyInSettings'] = {
            amount: String(fields.get('price')), pointsPerBuyIn: Number(ratio), capHalves, expectedVersion: game.rowVersion,
          }
          void save(async () => {
            await send<Game>(session, url + '/settings', 'PUT', body)
            return 'Buy-in settings saved.'
          })
        }}>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ py: 1 }}>
            <TextField size="small" name="price" label={'Price (' + game.currencyCode + ')'} defaultValue={game.buyInAmount} required />
            <TextField size="small" name="ratio" label="Points per buy-in" defaultValue={game.pointsPerBuyIn} required />
            <TextField size="small" name="cap" label="Player cap (optional)" defaultValue={ledger.capHalves == null ? '' : quantity(ledger.capHalves)} />
            <Button type="submit" disabled={disabled}>Save settings</Button>
          </Stack>
          <Typography variant="caption">Settings lock after the first purchase.</Typography>
        </Box>}
        {ledger.totals.map(total => {
          const person = game.participants.find(p => p.id === total.participantId)
          if (!person) return null
          const remaining = Number(ledger.capHalves ?? 200000) - Number(total.halves)
          const text = inputs[person.id] ?? '1'
          return <Stack key={person.id} role="group" aria-label={person.displayName + ' purchases'} spacing={1}>
            <Divider />
            <Typography><strong>{person.displayName}</strong> · {quantity(total.halves)} buy-ins · {total.points} points · {game.currencyCode} {total.amount}</Typography>
            {ledger.canRecord && (remaining <= 0 ? <Typography>Player limit reached</Typography> :
              <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: 'wrap', alignItems: 'center' }}>
                <Button variant="outlined" disabled={disabled} onClick={() => buy(person.id, '0.5')}>+0.5</Button>
                <Button variant="outlined" disabled={disabled || remaining < 2} onClick={() => buy(person.id, '1')}>+1</Button>
                <TextField size="small" sx={{ width: 136 }} label="Buy-ins" value={text}
                  slotProps={{ htmlInput: { inputMode: 'decimal', 'aria-label': 'Buy-ins for ' + person.displayName } }}
                  onChange={event => setInputs({ ...inputs, [person.id]: event.target.value })} />
                <Button variant="contained" disabled={disabled} onClick={() => buy(person.id, text)}>Record buy-in</Button>
              </Stack>)}
          </Stack>
        })}
      </>}
    </Stack>
  )
}
