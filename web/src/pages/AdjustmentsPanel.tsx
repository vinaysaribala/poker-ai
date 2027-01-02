import { useEffect, useRef, useState } from 'react'
import { Alert, Button, MenuItem, Stack, TextField, Typography } from '@mui/material'
import type { components } from '../../../contracts/generated/poker-api-v1'
import type { AuthSession } from '../auth/authClient'

type Game = components['schemas']['GameView']
type Ledger = components['schemas']['AdjustmentLedger']
type Request = components['schemas']['AdjustmentRequest']
type Receipt = components['schemas']['AdjustmentReceipt']
type Preview = components['schemas']['AutoAdjustmentPreviewResponse']
type AutoRequest = components['schemas']['AutoAdjustmentConfirmationRequest']
type AutoReceipt = components['schemas']['AutoAdjustmentReceipt']
type Pending = { kind?: 'manual'; key: string; body: Request }
  | { kind: 'auto'; key: string; body: AutoRequest }
type Draft = {
  participantId: string
  version: number | null
  points: string
  reason: string
  linkage: string
  returnId: string
}

function emptyDraft(participantId: string, version: number | null): Draft {
  return { participantId, version, points: '', reason: '', linkage: '', returnId: '' }
}

class Rejected extends Error {}
class AccessUnavailable extends Rejected {}
class StaleVersion extends Rejected {}
class StaleUncommitted extends StaleVersion {}

function restore(scope: string): Pending | undefined {
  const raw = localStorage.getItem(scope)
  if (raw === null) return
  const saved = JSON.parse(raw)
  const body = saved?.body
  if (saved?.kind === 'auto') {
    if (typeof saved.key !== 'string' || !saved.key
        || typeof body?.previewToken !== 'string' || !body.previewToken
        || !Number.isSafeInteger(body.expectedVersion) || body.expectedVersion <= 0
        || typeof body.reason !== 'string' || !body.reason.trim() || body.reason.trim().length > 500
        || !Array.isArray(body.links) || body.links.length === 0
        || body.links.some((link: { participantId?: unknown; linkage?: unknown; returnEntryId?: unknown }) =>
          typeof link?.participantId !== 'string' || !link.participantId
          || !((link.linkage === 'Independent' && link.returnEntryId === null)
            || (link.linkage === 'ReturnLinked' && typeof link.returnEntryId === 'string' && link.returnEntryId)))
        || new Set(body.links.map((link: { participantId: string }) => link.participantId)).size !== body.links.length)
      throw new Error('Invalid saved automatic adjustment')
    return saved
  }
  if (saved?.kind !== undefined && saved.kind !== 'manual') throw new Error('Invalid saved adjustment kind')
  if (typeof saved?.key !== 'string' || !saved.key
      || typeof body?.participantId !== 'string'
      || !Number.isSafeInteger(body.points) || body.points <= 0
      || !Number.isSafeInteger(body.expectedVersion) || body.expectedVersion <= 0
      || typeof body.reason !== 'string' || !body.reason.trim() || body.reason.trim().length > 500
      || !((body.linkage === 'Independent' && body.returnEntryId === null)
        || (body.linkage === 'ReturnLinked' && typeof body.returnEntryId === 'string' && body.returnEntryId))) {
    throw new Error('Invalid saved adjustment')
  }
  return saved
}

async function send<T>(session: AuthSession, url: string, method = 'GET', body?: object, key?: string): Promise<T> {
  const response = await fetch(url, {
    method,
    headers: {
      Authorization: 'Bearer ' + await session.getAccessToken(),
      ...(key ? { 'Idempotency-Key': key } : {}),
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!response.ok) {
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Rejected(problem?.errors?.adjustments?.[0] ?? 'Check the adjustment values.')
    }
    if (response.status === 409) {
      const problem = await response.json().catch(() => null)
      if (problem?.type === 'urn:poker-ai:adjustment:stale-uncommitted')
        throw new StaleUncommitted('The saved adjustment was not recorded. Review the latest results before trying again.')
      throw new StaleVersion('Game changed. Refresh and review the latest results.')
    }
    if ([401, 403, 404].includes(response.status))
      throw new AccessUnavailable('Adjustment access unavailable. Check your permissions.')
    throw new Error('Adjustment service unavailable.')
  }
  return response.json()
}

function AutoPreview({ game, ledger, session, url, disabled, onConfirm }: {
  game: Game; ledger: Ledger; session: AuthSession; url: string; disabled: boolean
  onConfirm: (body: AutoRequest) => void
}) {
  const [preview, setPreview] = useState<Preview>()
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const [reason, setReason] = useState('')
  const [links, setLinks] = useState<Record<string, { linkage: string; returnId: string }>>({})
  const mounted = useRef(false)

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
  }, [])

  async function load() {
    setPreview(undefined)
    setError('')
    setReason('')
    setLinks({})
    setLoading(true)
    try {
      const data = await send<Preview>(session, url + '/auto-preview')
      if (mounted.current) setPreview(data)
    } catch (failure) {
      if (mounted.current)
        setError(failure instanceof Rejected ? failure.message : 'Could not load the Auto Adjust preview.')
    } finally {
      if (mounted.current) setLoading(false)
    }
  }

  const current = preview && !disabled && Number(preview.version) === Number(ledger.version)
    && Number(preview.version) === Number(game.rowVersion)
  const affected = preview?.lines.filter(line => Number(line.signedPoints) !== 0) ?? []
  const ready = !!current && !!preview.previewToken && reason.trim().length > 0 && reason.trim().length <= 500
    && affected.length > 0 && affected.every(line => {
      const link = links[line.participantId]
      return link?.linkage === 'Independent' || (link?.linkage === 'ReturnLinked'
        && ledger.returns.some(item => item.entryId === link.returnId && item.participantId === line.participantId))
    })
  return <Stack spacing={1}>
    <Button onClick={() => void load()} disabled={disabled || loading}>Preview Auto Adjust</Button>
    {error && <Alert severity="error">{error}</Alert>}
    {preview && !current && <Alert severity="warning">Game changed. Refresh and review a new preview.</Alert>}
    {current && <Stack spacing={1}>
      <Typography variant="h6">Auto Adjust preview — not recorded</Typography>
      <Typography>Preview for game version {String(preview.version)}. Review each relationship before confirming.</Typography>
      <Typography>Remaining discrepancy: {String(preview.discrepancy)} points. Proportional shares use corrected poker results, excluding expenses; remainder ties follow joining order.</Typography>
      {preview.lines.map(line => <Typography key={line.participantId}>
        {game.participants.find(participant => participant.id === line.participantId)?.displayName ?? line.participantId}:
        {' '}current {String(line.currentPoints)} · proposed {String(line.signedPoints)} · projected {String(line.projectedPoints)} points
      </Typography>)}
      <TextField label="Auto Adjust reason" value={reason} onChange={event => setReason(event.target.value)} />
      {affected.map(line => {
        const name = game.participants.find(participant => participant.id === line.participantId)?.displayName ?? line.participantId
        const link = links[line.participantId]
        return <Stack key={line.participantId} spacing={1}>
          <TextField select label={`Adjustment relationship for ${name}`} value={link?.linkage ?? ''}
            onChange={event => {
              const linkage = event.target.value
              setLinks(previous => ({ ...previous, [line.participantId]: { linkage, returnId: '' } }))
            }}>
            <MenuItem value="Independent">Independent of a return</MenuItem>
            <MenuItem value="ReturnLinked">Linked to a specific return</MenuItem>
          </TextField>
          {link?.linkage === 'ReturnLinked' && <TextField select label={`Linked return for ${name}`} value={link.returnId}
            onChange={event => {
              const returnId = event.target.value
              setLinks(previous => ({ ...previous, [line.participantId]: { linkage: 'ReturnLinked', returnId } }))
            }}>
            {ledger.returns.filter(item => item.participantId === line.participantId).map(item =>
              <MenuItem key={item.entryId} value={item.entryId}>{String(item.points)} points · {item.recordedAt} · {item.entryId}</MenuItem>)}
          </TextField>}
        </Stack>
      })}
      <Button variant="contained" disabled={!ready} onClick={() => onConfirm({
        previewToken: preview.previewToken, expectedVersion: preview.version, reason: reason.trim(),
        links: affected.map(line => ({
          participantId: line.participantId, linkage: links[line.participantId].linkage,
          returnEntryId: links[line.participantId].linkage === 'ReturnLinked' ? links[line.participantId].returnId : null,
        })),
      })}>Confirm Auto Adjust</Button>
    </Stack>}
  </Stack>
}

export function AdjustmentsPanel({ game, session, onGame, reversalVersion = 0 }: {
  game: Game; session: AuthSession; onGame: (game: Game) => void
  reversalVersion?: number
}) {
  const gameUrl = `/api/v1/groups/${game.groupId}/games/${game.id}`
  const url = gameUrl + '/adjustments'
  const actor = session.accountKey
  const scope = 'poker.pending-adjustment:' + JSON.stringify([actor, game.groupId, game.id])
  const [loadedLedger, setLedger] = useState<Ledger>()
  const ledger = loadedLedger && Number(loadedLedger.version) >= reversalVersion ? loadedLedger : undefined
  const [loadError, setLoadError] = useState('')
  const [gameRefreshError, setGameRefreshError] = useState('')
  const [reload, setReload] = useState(0)
  const [draft, setDraft] = useState<Draft>(() => emptyDraft('', null))
  const { participantId, points, reason, linkage, returnId } = draft
  const [pending, setPending] = useState<Pending | null | undefined>(() => {
    try { return actor ? restore(scope) : null } catch { return null }
  })
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const mounted = useRef(false)
  const sending = useRef(false)

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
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
    void send<Ledger>(session, url).then(data => {
      if (!active) return
      setLoadError('')
      setLedger(data)
      setDraft(previous => {
        const participant = data.totals.some(item => item.participantId === previous.participantId)
          ? previous.participantId : data.totals[0]?.participantId ?? ''
        const version = Number(data.version)
        return participant === previous.participantId && version === previous.version
          ? previous : emptyDraft(participant, version)
      })
    }).catch(() => {
      if (active) {
        setLedger(undefined)
        setLoadError('Could not load adjustment results. Refresh to try again.')
      }
    })
    return () => { active = false }
  }, [session, url, game.rowVersion, reversalVersion, reload])

  function submit(command: Pending) {
    if (sending.current) return
    sending.current = true
    setSaving(true)
    setError('')
    setNotice('')
    void (async () => {
      try {
        if (!actor || session.accountKey !== actor)
          throw new Rejected('Sign in again before recording an adjustment.')
        let alreadySaved = false
        try {
          await navigator.locks.request(scope, () => {
            const saved = restore(scope)
            if (saved && saved.key !== command.key) {
              setPending(saved)
              throw new Rejected('Resolve the previous adjustment first.')
            }
            if (!saved && pending) {
              setPending(undefined)
              throw new Rejected('This adjustment was resolved in another tab. Refresh the results.')
            }
            alreadySaved = !!saved
            if (!saved) localStorage.setItem(scope, JSON.stringify(command))
          })
        } catch (failure) {
          if (failure instanceof Rejected) throw failure
          throw new Rejected('Cannot save retry details. No adjustment was sent.')
        }
        setPending(command)

        async function clearPending() {
          await navigator.locks.request(scope, () => {
            if (restore(scope)?.key === command.key) localStorage.removeItem(scope)
            setPending(restore(scope))
          })
        }

        let receipt: Receipt | AutoReceipt
        try {
          receipt = await send<Receipt | AutoReceipt>(
            session, command.kind === 'auto' ? url + '/auto-confirm' : url, 'POST', command.body, command.key)
        } catch (failure) {
          if (failure instanceof StaleUncommitted) {
            if (mounted.current) setLedger(undefined)
            await clearPending()
          } else if (failure instanceof Rejected && !alreadySaved)
            await clearPending()
          throw failure
        }
        await clearPending()
        if (mounted.current) {
          setDraft(previous => emptyDraft(previous.participantId, previous.version))
          setNotice('adjustments' in receipt
            ? `Recorded automatic adjustments: ${receipt.adjustments.length}.`
            : `Recorded ${receipt.signedPoints} adjustment points.`)
        }
      } catch (failure) {
        if (mounted.current) {
          if (failure instanceof StaleVersion)
            setDraft(previous => emptyDraft(previous.participantId, previous.version))
          setError(failure instanceof Rejected
            ? failure.message : 'Could not confirm the adjustment. Retry the saved request before making another.')
        }
      } finally {
        try {
          const updated = await send<Game>(session, gameUrl)
          if (mounted.current) {
            onGame(updated)
            setGameRefreshError('')
          }
        } catch {
          if (mounted.current) setGameRefreshError('Could not refresh the game. Reload before continuing.')
        }
        if (mounted.current) {
          setReload(value => value + 1)
          setSaving(false)
        }
        sending.current = false
      }
    })()
  }

  const quantity = Number(points)
  const validPoints = /^[1-9]\d*$/.test(points) && Number.isSafeInteger(quantity)
  const selected = ledger?.totals.find(item => item.participantId === participantId)
  const allReturnsRecorded = !!ledger && ledger.discrepancy !== null
    && ledger.totals.length >= 2 && ledger.totals.every(item => item.hasReturn)
  const discrepancy = Number(ledger?.discrepancy ?? 0)
  const result = Number(selected?.correctedResult ?? 0)
  const maxPoints = discrepancy > 0 && result < 0
    ? Math.min(discrepancy, -result)
    : discrepancy < 0 && result > 0 ? Math.min(-discrepancy, result) : 0
  const selectedReturnExists = ledger?.returns.some(item => item.entryId === returnId && item.participantId === participantId)
  const ready = !loadError && !gameRefreshError && !!ledger?.canAdjust && allReturnsRecorded
    && validPoints && quantity <= maxPoints && reason.trim().length > 0 && reason.trim().length <= 500
    && !!participantId && (linkage === 'Independent' || (linkage === 'ReturnLinked' && selectedReturnExists))
    && draft.version !== null && Number.isSafeInteger(draft.version) && draft.version > 0
    && draft.version === Number(ledger.version) && draft.version === Number(game.rowVersion)

  const name = (id: string) => game.participants.find(participant => participant.id === id)?.displayName ?? id

  return <Stack spacing={2} sx={{ pt: 2 }}>
    <Typography variant="h6">Manual discrepancy adjustments</Typography>
    <Typography>Original and corrected poker results exclude expenses. Adjustments never overwrite returns.</Typography>
    {loadError && <Alert severity="error">{loadError}</Alert>}
    {reversalVersion > 0 && (Number(game.rowVersion) < reversalVersion || !ledger)
      && <Alert severity="info">Adjustment results are refreshing after a reversal.</Alert>}
    {gameRefreshError && <Alert severity="error">{gameRefreshError}</Alert>}
    {error && <Alert severity="error">{error}</Alert>}
    {notice && <Alert severity="success">{notice}</Alert>}
    {pending === null && <Alert severity="error">Saved retry details are unavailable or invalid. Do not create another adjustment; resolve the saved request first.</Alert>}
    {pending && <Alert severity="warning">An adjustment may have been recorded. Retry the saved request to confirm its outcome.</Alert>}
    {ledger && <>
      {allReturnsRecorded
        ? <Typography>Remaining discrepancy: {String(ledger.discrepancy)} points</Typography>
        : <Alert severity="info">At least two participants and an explicit return for each are required before adjusting.</Alert>}
      {ledger.totals.map(total => <Typography key={total.participantId}>
        {name(total.participantId)}: {total.hasReturn
          ? `original ${String(total.originalResult)} · adjustments ${String(total.activeAdjustments)} · corrected ${String(total.correctedResult)} points`
          : 'return not recorded; results unavailable'}
      </Typography>)}
      {ledger.adjustments.map(item => <Typography key={item.entryId}>
        {name(item.participantId)}: {String(item.signedPoints)} points · {item.reason ?? 'Reason unavailable'} · {item.linkage ?? 'Linkage unavailable'}
        {item.returnEntryId && ` · return ${item.returnEntryId}`} · actor {item.actorAccountId}
        {item.reversed && ' · reversed'}
      </Typography>)}
      {!ledger.canAdjust && <Alert severity="info">You do not have permission to record adjustments for this game.</Alert>}
      {ledger.canAdjust && <Stack spacing={2}>
        <AutoPreview key={JSON.stringify([game.rowVersion, ledger.version, reload, saving, pending !== undefined])}
          game={game} ledger={ledger} session={session} url={url}
          disabled={!allReturnsRecorded || discrepancy === 0 || Number(ledger.version) !== Number(game.rowVersion)
            || !!loadError || !!gameRefreshError || saving || pending !== undefined}
          onConfirm={body => submit({ kind: 'auto', key: crypto.randomUUID(), body })} />
        <TextField select label="Participant" value={participantId} onChange={event => {
          const participant = event.target.value
          setDraft(previous => participant === previous.participantId
            ? previous : emptyDraft(participant, previous.version))
        }} disabled={saving || pending !== undefined}>
          {ledger.totals.map(total => <MenuItem key={total.participantId} value={total.participantId}>{name(total.participantId)}</MenuItem>)}
        </TextField>
        {allReturnsRecorded && <Typography>{discrepancy > 0 ? 'Credit' : discrepancy < 0 ? 'Deduction' : 'No adjustment needed'} ·
          maximum {maxPoints} points for this participant</Typography>}
        <TextField label="Whole points" value={points} onChange={event => {
          const value = event.target.value
          setDraft(previous => ({ ...previous, points: value }))
        }}
          inputMode="numeric" disabled={saving || pending !== undefined} />
        <TextField label="Reason" value={reason} onChange={event => {
          const value = event.target.value
          setDraft(previous => ({ ...previous, reason: value }))
        }}
          disabled={saving || pending !== undefined} />
        <TextField select label="Adjustment relationship" value={linkage} onChange={event => {
          const value = event.target.value
          setDraft(previous => ({ ...previous, linkage: value, returnId: '' }))
        }} disabled={saving || pending !== undefined}>
          <MenuItem value="Independent">Independent of a return</MenuItem>
          <MenuItem value="ReturnLinked">Linked to a specific return</MenuItem>
        </TextField>
        {linkage === 'ReturnLinked' && <TextField select label="Linked return" value={returnId}
          onChange={event => {
            const value = event.target.value
            setDraft(previous => ({ ...previous, returnId: value }))
          }} disabled={saving || pending !== undefined}>
          {ledger.returns.filter(item => item.participantId === participantId).map(item =>
            <MenuItem key={item.entryId} value={item.entryId}>{String(item.points)} points · {item.recordedAt} · {item.entryId}</MenuItem>)}
        </TextField>}
        <Button variant="contained" disabled={!ready || saving || pending !== undefined} onClick={() => {
          if (draft.version === null) {
            setError('Review the current results before recording an adjustment.')
            return
          }
          submit({
            key: crypto.randomUUID(),
            body: { participantId, points: quantity, reason: reason.trim(), linkage,
              returnEntryId: linkage === 'ReturnLinked' ? returnId : null, expectedVersion: draft.version },
          })
        }}>Record adjustment</Button>
      </Stack>}
    </>}
    {pending && <Button disabled={saving} onClick={() => submit(pending)}>Retry saved adjustment</Button>}
    {loadError && <Button onClick={() => setReload(value => value + 1)}>Refresh adjustments</Button>}
  </Stack>
}
