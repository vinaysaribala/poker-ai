import { useEffect, useLayoutEffect, useRef, useState, type FormEvent } from 'react'
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'

type Game = components['schemas']['GameView']
type Profile = components['schemas']['GroupProfile']
type Operation = components['schemas']['ParticipantTransition']
type Plan = components['schemas']['ParticipantTransitionPlan']
type PlanRequest = components['schemas']['ParticipantPlanRequest']

const operations: { value: Operation; label: string }[] = [
  { value: 'LateJoin', label: 'Late join' },
  { value: 'EarlyDeparture', label: 'Early departure' },
  { value: 'TemporaryAbsence', label: 'Temporary absence' },
  { value: 'Removal', label: 'Removal' },
  { value: 'Rejoin', label: 'Rejoin' },
]

export function ParticipantPlansPanel({ game, profiles, session, onGame }: {
  game: Game; profiles: Profile[]; session: AuthSession; onGame: (game: Game) => void
}) {
  const [operation, setOperation] = useState<Operation>('Removal')
  const [target, setTarget] = useState('')
  const [reason, setReason] = useState('')
  const [plan, setPlan] = useState<Plan | null>(null)
  const [stale, setStale] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const mounted = useRef(false)
  const requestId = useRef(0)
  const currentVersion = useRef(game.rowVersion)
  const gameUrl = `/api/v1/groups/${game.groupId}/games/${game.id}`
  const availableProfiles = profiles.filter(profile =>
    !game.participants.some(participant => participant.profileId === profile.id))
  const requiresReason = operation === 'Removal' || operation === 'Rejoin'
  const planIsStale = stale || (plan !== null && String(plan.gameVersion) !== String(game.rowVersion))

  useLayoutEffect(() => {
    currentVersion.current = game.rowVersion
  }, [game.rowVersion])

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false; requestId.current += 1 }
  }, [])

  function clearPlan() {
    requestId.current += 1
    setPlan(null)
    setError('')
  }

  async function preview(event: FormEvent) {
    event.preventDefault()
    if (busy || planIsStale || !target || (requiresReason && !reason.trim())) return
    const id = ++requestId.current
    const version = game.rowVersion
    const body: PlanRequest = {
      operation,
      participantId: operation === 'LateJoin' ? null : target,
      profileId: operation === 'LateJoin' ? target : null,
      expectedVersion: version,
      reason: reason.trim() || null,
    }
    setBusy(true)
    setPlan(null)
    setStale(false)
    setError('')
    try {
      const token = await session.getAccessToken()
      const response = await fetch(`${gameUrl}/participant-transition-plans`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
        cache: 'no-store',
      })
      if (response.status === 409) {
        if (mounted.current && id === requestId.current) setStale(true)
        return
      }
      if (response.status === 400) {
        const problem = await response.json() as { errors?: { transition?: string[] } }
        throw new Error(problem.errors?.transition?.[0] ?? 'The transition cannot be planned.')
      }
      if (response.status === 401 || response.status === 403 || response.status === 404)
        throw new Error('You do not have access to this transition plan.')
      if (!response.ok) throw new Error('The transition plan could not be loaded.')
      const result = await response.json() as Plan
      if (!mounted.current || id !== requestId.current) return
      if (String(version) !== String(currentVersion.current) || String(result.gameVersion) !== String(version)) {
        setStale(true)
        return
      }
      setPlan(result)
    } catch (failure) {
      if (mounted.current && id === requestId.current)
        setError(failure instanceof Error ? failure.message : 'The transition plan could not be loaded.')
    } finally {
      if (mounted.current && id === requestId.current) setBusy(false)
    }
  }

  async function refreshGame() {
    if (busy) return
    const id = ++requestId.current
    setBusy(true)
    setError('')
    try {
      const token = await session.getAccessToken()
      const response = await fetch(gameUrl, {
        headers: { Authorization: `Bearer ${token}` },
        cache: 'no-store',
      })
      if (!response.ok) throw new Error('The latest game could not be loaded. Check access and try again.')
      const latest = await response.json() as Game
      if (!mounted.current || id !== requestId.current) return
      onGame(latest)
      setPlan(null)
      setStale(false)
    } catch (failure) {
      if (mounted.current && id === requestId.current)
        setError(failure instanceof Error ? failure.message : 'The latest game could not be loaded.')
    } finally {
      if (mounted.current && id === requestId.current) setBusy(false)
    }
  }

  function participantName(id: string) {
    return game.participants.find(participant => participant.id === id)?.displayName ?? id
  }

  return <Stack spacing={1.5} sx={{ mt: 2 }}>
    <Typography component="h4" variant="h6">Participant transition preview</Typography>
    <Typography>This preview does not apply the transition or change financial records.</Typography>
    {error && <Alert severity="error">{error}</Alert>}
    {planIsStale && <Alert severity="warning" action={
      <Button onClick={refreshGame} disabled={busy}>Reload game</Button>
    }>The game changed. Reload and request a new preview.</Alert>}
    <Stack component="form" onSubmit={preview} spacing={1.5}>
      <TextField select label="Transition" value={operation} disabled={busy || planIsStale}
        onChange={event => {
          setOperation(event.target.value as Operation)
          setTarget('')
          clearPlan()
        }}>
        {operations.map(item => <MenuItem key={item.value} value={item.value}>{item.label}</MenuItem>)}
      </TextField>
      <TextField select label={operation === 'LateJoin' ? 'Profile to join' : 'Participant'}
        value={target} disabled={busy || planIsStale} onChange={event => { setTarget(event.target.value); clearPlan() }}>
        {operation === 'LateJoin'
          ? availableProfiles.map(profile => <MenuItem key={profile.id} value={profile.id}>{profile.displayName}</MenuItem>)
          : game.participants.map(participant => <MenuItem key={participant.id} value={participant.id}>{participant.displayName}</MenuItem>)}
      </TextField>
      <TextField label="Reason" value={reason} disabled={busy || planIsStale} required={requiresReason}
        slotProps={{ htmlInput: { maxLength: 500 } }}
        onChange={event => { setReason(event.target.value); clearPlan() }} />
      <Button type="submit" variant="outlined" disabled={busy || planIsStale || !target || (requiresReason && !reason.trim())}>
        Preview transition
      </Button>
    </Stack>
    {plan && !planIsStale && <Stack spacing={1} aria-label="Transition preview">
      <Typography variant="subtitle1">Preview for game version {plan.gameVersion}</Typography>
      <Typography>Return required: {plan.requiresReturn ? 'Yes' : 'No'}; fresh return required: {plan.requiresFreshReturn ? 'Yes' : 'No'}</Typography>
      <Typography>Settlement preview invalidated: {plan.invalidatesPreview ? 'Yes' : 'No'}; points restored: {plan.restoredPoints}</Typography>
      <Typography>Entries to reverse: {plan.entriesToReverse.join(', ') || 'None'}</Typography>
      <Typography>Paid expenses to reverse: {plan.paidExpensesToReverse.join(', ') || 'None'}</Typography>
      <Typography>Expenses to redistribute: {plan.expensesToRedistribute.length || 'None'}</Typography>
      {plan.expensesToRedistribute.map(expense => <Typography key={expense.expenseId}>
        Expense {expense.expenseId}: {expense.minorUnitAmount} minor units, payer {participantName(expense.payerParticipantId)},
        remaining contributors {expense.remainingContributorIds.map(participantName).join(', ')}
      </Typography>)}
      <Typography>Adjustments preserved: {plan.preservedAdjustmentIds.join(', ') || 'None'}</Typography>
      <Typography>Draft proposals to cancel: {plan.draftProposalIdsToCancel.join(', ') || 'None'}</Typography>
      <Typography>Instructions to cancel: {plan.instructionIdsToCancel.join(', ') || 'None'}</Typography>
    </Stack>}
  </Stack>
}
