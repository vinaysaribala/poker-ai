import { useEffect, useRef, useState, type FormEvent } from 'react'
import {
  Alert, Button, Checkbox, FormControlLabel, FormGroup, MenuItem, Stack, TextField, Typography,
} from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'
import { validateExpenseCents } from '../utils/financialPrecision'

type Game = components['schemas']['GameView']
type Ledger = components['schemas']['ExpenseLedger']
type Receipt = components['schemas']['ExpenseReceipt']
type DefaultsReceipt = components['schemas']['ExpenseDefaultsReceipt']
type ExpenseRequest = components['schemas']['ExpenseRequest']
type Pending = { key: string; body: ExpenseRequest }

class Rejected extends Error {}
class AccessUnavailable extends Rejected {}
class NotVisible extends AccessUnavailable {}

function restoreExpense(scope: string): Pending | undefined {
  const raw = localStorage.getItem(scope)
  if (raw === null) return
  const value: unknown = JSON.parse(raw)
  if (typeof value !== 'object' || value === null || !('key' in value) ||
      typeof value.key !== 'string' || !value.key || !('body' in value) ||
      typeof value.body !== 'object' || value.body === null) throw new Error('Invalid saved expense')
  const body = value.body
  if (!('amount' in body) || typeof body.amount !== 'string' ||
      !('description' in body) || typeof body.description !== 'string' ||
      !('category' in body) || !(body.category === null || typeof body.category === 'string') ||
      !('note' in body) || !(body.note === null || typeof body.note === 'string') ||
      !('payerParticipantId' in body) || typeof body.payerParticipantId !== 'string' ||
      !('contributorParticipantIds' in body) || !Array.isArray(body.contributorParticipantIds) ||
      !body.contributorParticipantIds.every((id: unknown) => typeof id === 'string') ||
      ('useGameDefaults' in body && typeof body.useGameDefaults !== 'boolean') ||
      !('expectedVersion' in body) || !Number.isSafeInteger(body.expectedVersion) ||
      typeof body.expectedVersion !== 'number' || body.expectedVersion <= 0) {
    throw new Error('Invalid saved expense')
  }
  return {
    key: value.key,
    body: {
      amount: body.amount, description: body.description, category: body.category, note: body.note,
      payerParticipantId: body.payerParticipantId,
      contributorParticipantIds: body.contributorParticipantIds,
      expectedVersion: body.expectedVersion,
      useGameDefaults: 'useGameDefaults' in body && body.useGameDefaults === true,
    },
  }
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
    if (response.status === 409)
      throw new Rejected('Game changed. Refresh before saving defaults or recording an expense.')
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Rejected(problem?.errors?.expense?.[0] ?? 'Check the expense values.')
    }
    if (response.status === 404) throw new NotVisible('Expense access unavailable. Check your permissions.')
    if ([401, 403].includes(response.status))
      throw new AccessUnavailable('Expense access unavailable. Check your permissions.')
    throw new Error('Expense service unavailable.')
  }
  return response.json()
}

export function ExpensesPanel({ game, session, onGame, onAvailabilityChange, reversalVersion = 0 }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
  onAvailabilityChange: (available: boolean) => void
  reversalVersion?: number
}) {
  const gameUrl = '/api/v1/groups/' + game.groupId + '/games/' + game.id
  const url = gameUrl + '/expenses'
  const requiredVersion = Math.max(Number(game.rowVersion), reversalVersion)
  const actor = session.accountKey
  const scope = 'poker.pending-expense:' + JSON.stringify([actor, game.groupId, game.id])
  const [ledger, setLedger] = useState<Ledger>()
  const [loadingError, setLoadingError] = useState('')
  const [unavailable, setUnavailable] = useState(false)
  const [reload, setReload] = useState(0)
  const [payer, setPayer] = useState('')
  const [contributors, setContributors] = useState<string[]>([])
  const [defaultContributors, setDefaultContributors] = useState<string[]>([])
  const [defaultContributorDraft, setDefaultContributorDraft] = useState<string[]>([])
  const [useDefaults, setUseDefaults] = useState(false)
  const [amount, setAmount] = useState('')
  const [description, setDescription] = useState('')
  const [category, setCategory] = useState('')
  const [note, setNote] = useState('')
  const [draftVersion, setDraftVersion] = useState<number | null>(null)
  const [pending, setPending] = useState<Pending | null | undefined>(() => {
    try { return actor ? restoreExpense(scope) : null } catch { return null }
  })
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [recorded, setRecorded] = useState<Receipt>()
  const mounted = useRef(false)
  const sending = useRef(false)

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
  }, [])

  useEffect(() => {
    function sync(event: StorageEvent) {
      if (actor && event.key === scope) {
        try { setPending(restoreExpense(scope)) } catch { setPending(null) }
      }
    }
    window.addEventListener('storage', sync)
    return () => window.removeEventListener('storage', sync)
  }, [actor, scope])

  useEffect(() => {
    let active = true
    void send<Ledger>(session, url).then(data => {
      if (!active) return
      setLedger(data)
      setDefaultContributors(data.defaultContributorParticipantIds)
      setDefaultContributorDraft(data.defaultContributorParticipantIds)
      if (data.defaultContributorParticipantIds.length === 0) setUseDefaults(false)
      setUnavailable(false)
      setLoadingError('')
      onAvailabilityChange(true)
    }).catch(failure => {
      if (!active) return
      setLedger(undefined)
      if (failure instanceof NotVisible) {
        setUnavailable(true)
        setLoadingError('')
        onAvailabilityChange(false)
      } else {
        setUnavailable(false)
        setLoadingError(failure instanceof AccessUnavailable
          ? failure.message : 'Expense history unavailable. Refresh to try again.')
        onAvailabilityChange(true)
      }
    })
    return () => { active = false }
  }, [session, url, requiredVersion, reload, onAvailabilityChange])

  function submit(command: Pending) {
    if (sending.current) return
    sending.current = true
    setSaving(true)
    setRecorded(undefined)
    setError('')
    void (async () => {
      try {
        if (!actor || session.accountKey !== actor)
          throw new Rejected('Sign in again before recording an expense.')
        try {
          await navigator.locks.request(scope, () => {
            const saved = restoreExpense(scope)
            if (saved && saved.key !== command.key) {
              setPending(saved)
              throw new Rejected('Confirm the previous expense first.')
            }
            if (!saved && pending) {
              setPending(undefined)
              throw new Rejected('This expense was resolved in another tab. Refresh the history.')
            }
            if (!saved) localStorage.setItem(scope, JSON.stringify(command))
          })
        } catch (failure) {
          if (failure instanceof Rejected) throw failure
          throw new Rejected('Cannot save retry details. No expense was sent.')
        }
        if (mounted.current) setPending(command)

        async function clearExpense() {
          await navigator.locks.request(scope, () => {
            if (restoreExpense(scope)?.key === command.key) localStorage.removeItem(scope)
            if (mounted.current) setPending(restoreExpense(scope))
          })
        }
        let receipt: Receipt
        try {
          receipt = await send<Receipt>(session, url, 'POST', command.body, command.key)
        } catch (failure) {
          if (failure instanceof Rejected && !(pending && failure instanceof AccessUnavailable)) await clearExpense()
          throw failure
        }
        await clearExpense()
        if (mounted.current) {
          setAmount('')
          setDescription('')
          setCategory('')
          setNote('')
          setContributors([])
          setDraftVersion(null)
          setRecorded(receipt)
        }
      } catch (failure) {
        if (mounted.current)
          setError(failure instanceof Rejected ? failure.message : 'Could not confirm the expense. Retry the same expense.')
      } finally {
        try {
          const current = await send<Game>(session, gameUrl)
          if (mounted.current) onGame(current)
        } catch {
          if (mounted.current) setLoadingError('Could not refresh the game. Reload before recording another expense.')
        }
        if (mounted.current) {
          setReload(value => value + 1)
          setSaving(false)
        }
        sending.current = false
      }
    })()
  }

  function record(event: FormEvent) {
    event.preventDefault()
    const version = Number(game.rowVersion)
    if (draftVersion !== null && draftVersion !== version) {
      setError('Review the updated game and contributors before recording this expense.')
      return
    }
    if (!selectedPayer ||
        !description.trim() || !validateExpenseCents(amount).valid ||
        !Number.isSafeInteger(version) || version <= 0) {
      setError('Choose a payer, description and valid amount for the current game.')
      return
    }
    submit({
      key: crypto.randomUUID(),
      body: {
        amount: amount.trim(), description: description.trim(), category: category.trim() || null,
        note: note.trim() || null, payerParticipantId: selectedPayer,
        contributorParticipantIds: useDefaults ? [] : contributors.filter(id => id !== selectedPayer),
        expectedVersion: version,
        useGameDefaults: useDefaults,
      },
    })
  }

  async function saveDefaults() {
    if (!ledger || !ledger.canManage) return
    const version = Number(game.rowVersion)
    if (!Number.isSafeInteger(version) || version <= 0) {
      setError('Refresh the game before saving expense defaults.')
      return
    }
    setSaving(true)
    setError('')
    try {
      const result = await send<DefaultsReceipt>(
        session,
        url + '/defaults',
        'PUT',
        {
          contributorParticipantIds: defaultContributorDraft,
          expectedVersion: version,
        },
        crypto.randomUUID(),
      )
      if (mounted.current) {
        setDefaultContributors(result.contributorParticipantIds)
        setDefaultContributorDraft(result.contributorParticipantIds)
        setUseDefaults(result.contributorParticipantIds.length > 0)
        setDraftVersion(Number(result.version))
        setReload(value => value + 1)
      }
    } catch (failure) {
      if (mounted.current)
        setError(failure instanceof Rejected ? failure.message : 'Could not save expense defaults. Refresh and retry.')
    } finally {
      try {
        const current = await send<Game>(session, gameUrl)
        if (mounted.current) onGame(current)
      } catch {
        if (mounted.current) setLoadingError('Could not refresh the game. Reload before recording another expense.')
      }
      if (mounted.current) setSaving(false)
    }
  }

  function reviewUpdatedGame() {
    setContributors(previous => previous.filter(id => participantIds.has(id) && id !== selectedPayer))
    setDefaultContributors(previous => previous.filter(id => participantIds.has(id)))
    setDefaultContributorDraft(previous => previous.filter(id => participantIds.has(id)))
    setUseDefaults(false)
    setDraftVersion(Number(game.rowVersion))
    setError('')
  }

  function updateDraft(setValue: (value: string) => void, value: string) {
    setDraftVersion(previous => previous ?? Number(game.rowVersion))
    setValue(value)
  }

  const participantIds = new Set(game.participants.map(participant => participant.id))
  const selectedPayer = participantIds.has(payer) ? payer : ''
  const draftOutdated = draftVersion !== null && draftVersion !== Number(game.rowVersion)
  if (unavailable && pending === undefined && !error) return null
  const ready = ledger && Number(ledger.version) === requiredVersion
  const gameCurrent = Number(game.rowVersion) === requiredVersion
  const disabled = saving || pending !== undefined
  const amountValidation = validateExpenseCents(amount)

  return (
    <Stack spacing={1.5} sx={{ mt: 2 }}>
      <Typography component="h4" variant="h6">Expenses</Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {recorded && Number(recorded.version) >= requiredVersion &&
        <Alert severity="success">Recorded {recorded.currencyCode} {recorded.amount}.</Alert>}
      {draftOutdated && <Alert severity="warning" action={
        <Button onClick={reviewUpdatedGame}>Review updated contributors</Button>
      }>The game changed while you were editing. Accepting removes contributors no longer in the game; review the updated payer and contributor choices before recording.</Alert>}
      {pending === null && <Alert severity="warning">Cannot verify saved expenses. Check your session and browser storage.</Alert>}
      {pending && !saving && ledger?.canManage && <Alert severity="warning" action={
        <Button onClick={() => submit(pending)}>Retry same expense</Button>
      }>The expense may have been saved. Retry with the same key to confirm.</Alert>}
      {loadingError && <Alert severity="warning" action={
        <Button onClick={() => setReload(value => value + 1)}>Refresh</Button>
      }>{loadingError}</Alert>}
      {ledger && !ready && <Alert severity="warning">Expense history is out of date. Refresh the game.</Alert>}
      {ready && !loadingError && <>
        {ledger.expenses.map(expense => {
          const payerName = game.participants.find(person => person.id === expense.payerParticipantId)?.displayName
          const names = expense.contributorParticipantIds.map(id =>
            game.participants.find(person => person.id === id)?.displayName ?? 'Unavailable participant')
          return <Stack key={expense.entryId} spacing={0.5}>
            <Typography><strong>{expense.description}</strong> · {expense.currencyCode} {expense.amount} · Payer: {payerName ?? 'Unavailable participant'}</Typography>
            <Typography variant="body2">Contributors: {names.join(', ')}</Typography>
            <Typography variant="body2">Shares: {expense.allocations.map(allocation => {
              const name = game.participants.find(person => person.id === allocation.participantId)?.displayName
                ?? 'Unavailable participant'
              return `${name} ${expense.currencyCode} ${allocation.amount}`
            }).join(', ')}</Typography>
            <Typography variant="body2">{expense.usesGameDefaults ? 'Game defaults' : 'Custom split'}</Typography>
            {expense.category && <Typography variant="body2">Category: {expense.category}</Typography>}
            {expense.note && <Typography variant="body2">Note: {expense.note}</Typography>}
          </Stack>
        })}
        {!gameCurrent && <Alert severity="warning">Refresh the game before recording another expense.</Alert>}
        {gameCurrent && ledger.canManage && game.participants.length > 0 && <Stack component="form" spacing={1.5} onSubmit={record}>
          <TextField select label="Expense payer" value={selectedPayer} disabled={disabled}
            onChange={event => updateDraft(setPayer, event.target.value)} required>
            {game.participants.map(person => <MenuItem key={person.id} value={person.id}>{person.displayName}</MenuItem>)}
          </TextField>
          <FormGroup>
            <Typography variant="body2">Contributors (payer is always included)</Typography>
            <FormControlLabel control={<Checkbox checked={useDefaults}
              disabled={disabled || defaultContributors.length === 0}
              onChange={event => {
                setDraftVersion(previous => previous ?? Number(game.rowVersion))
                setUseDefaults(event.target.checked)
              }} />}
            label={`Use game defaults${defaultContributors.length === 0 ? ' (not set)' : ''}`} />
            {game.participants.map(person => <FormControlLabel key={person.id}
              control={<Checkbox checked={person.id === selectedPayer || (useDefaults
                ? defaultContributors.includes(person.id) : contributors.includes(person.id))}
                disabled={disabled || useDefaults || person.id === selectedPayer}
                onChange={event => {
                  setDraftVersion(previous => previous ?? Number(game.rowVersion))
                  setUseDefaults(false)
                  setContributors(previous => event.target.checked
                    ? [...previous, person.id] : previous.filter(id => id !== person.id))
                }} />}
              label={person.displayName} />)}
          </FormGroup>
          {ledger.canManage && <FormGroup>
            <Typography variant="body2">Game default contributors</Typography>
            {game.participants.map(person => <FormControlLabel key={`default-${person.id}`}
              control={<Checkbox checked={defaultContributorDraft.includes(person.id)}
                disabled={disabled}
                onChange={event => {
                  setDraftVersion(previous => previous ?? Number(game.rowVersion))
                  setDefaultContributorDraft(previous => event.target.checked
                    ? [...previous, person.id] : previous.filter(id => id !== person.id))
                }} />}
              label={`Default ${person.displayName}`} />)}
            <Button type="button" variant="outlined" disabled={disabled || draftOutdated}
              onClick={() => void saveDefaults()}>
              Save game defaults
            </Button>
          </FormGroup>}
          <TextField label="Expense amount" value={amount} disabled={disabled} required
            onChange={event => updateDraft(setAmount, event.target.value)}
            helperText={amount ? amountValidation.message : `Amount in ${game.currencyCode}`} />
          <TextField label="Expense description" value={description} disabled={disabled} required
            onChange={event => updateDraft(setDescription, event.target.value)} slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField label="Expense category" value={category} disabled={disabled}
            onChange={event => updateDraft(setCategory, event.target.value)} slotProps={{ htmlInput: { maxLength: 64 } }} />
          <TextField label="Expense note" value={note} disabled={disabled}
            onChange={event => updateDraft(setNote, event.target.value)} slotProps={{ htmlInput: { maxLength: 500 } }}
            helperText="Avoid sensitive details; retry details are temporarily saved in this browser." />
          <Button type="submit" variant="contained"
            disabled={disabled || draftOutdated || !selectedPayer || !description.trim() || !amountValidation.valid}>
            Record expense
          </Button>
        </Stack>}
      </>}
    </Stack>
  )
}
