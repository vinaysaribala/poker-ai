import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import {
  Button,
  Checkbox,
  FormControlLabel,
  IconButton,
  MenuItem,
  Paper,
  Stack,
  Tab,
  Tabs,
  Tooltip,
  useMediaQuery,
  Table,
  TableBody,
  TableContainer,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import PersonRemoveIcon from '@mui/icons-material/PersonRemove'
import StarIcon from '@mui/icons-material/Star'
import StarBorderIcon from '@mui/icons-material/StarBorder'
import type { components } from '../../../contracts/generated/poker-api-v1'
import { getAuthSession, type AuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { BuyInPanel } from './BuyInPanel'
import { ReturnsPanel } from './ReturnsPanel'
import { AdjustmentsPanel } from './AdjustmentsPanel'
import { ExpensesPanel } from './ExpensesPanel'
import { ParticipantPlansPanel } from './ParticipantPlansPanel'
import { ReversalsPanel } from './ReversalsPanel'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { StatusAlert } from '../components/StatusAlert'
import { connectRealtime, type RealtimeConnection } from '../realtime/realtimeClient'

type Group = components['schemas']['GroupSettings']
type Access = components['schemas']['GroupAccessView']
type Profile = components['schemas']['GroupProfile']
type Game = components['schemas']['GameView']
type GameSection = 'players' | 'buy-ins' | 'returns' | 'expenses' | 'adjustments' | 'reversals'

const gameSections: { id: GameSection; label: string }[] = [
  { id: 'players', label: 'Players' },
  { id: 'buy-ins', label: 'Buy-ins' },
  { id: 'returns', label: 'Returns' },
  { id: 'expenses', label: 'Expenses' },
  { id: 'adjustments', label: 'Adjustments' },
  { id: 'reversals', label: 'Reversals' },
]

function isGameSection(value: string): value is GameSection {
  return gameSections.some(section => section.id === value)
}

function mergeGames(previous: Game[], incoming: Game[], createdDuringRead?: string): Game[] {
  const existing = new Map(previous.map(game => [game.id, game]))
  const merged = incoming.map(game => {
    const current = existing.get(game.id)
    existing.delete(game.id)
    return current && current.rowVersion > game.rowVersion ? current : game
  })
  const created = createdDuringRead && existing.get(createdDuringRead)
  return created ? [created, ...merged] : merged
}

function mergeGame(previous: Game[], incoming: Game): Game[] {
  if (!previous.some(game => game.id === incoming.id)) return [incoming, ...previous]
  return previous.map(game => game.id === incoming.id && game.rowVersion <= incoming.rowVersion
    ? incoming : game)
}

class Forbidden extends Error {}

async function request<T>(
  session: AuthSession,
  path: string,
  method = 'GET',
  body?: object,
): Promise<T> {
  let token: string
  try {
    token = await session.getAccessToken()
  } catch {
    throw new Error('Could not obtain an API token. Sign out and sign in again.')
  }
  let response: Response
  try {
    response = await fetch(path, {
      method,
      headers: {
        Authorization: `Bearer ${token}`,
        ...(body ? { 'Content-Type': 'application/json' } : {}),
      },
      body: body ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new Error('The API could not be reached. Check the API connection and try again.')
  }
  if (!response.ok) {
    if (response.status === 400) {
      const problem = await response.json().catch(() => null)
      throw new Error(problem?.errors?.settlement?.[0] ?? 'Check the values and try again.')
    }
    if (response.status === 401) throw new Error('Your API session is not valid. Sign in again.')
    if (response.status === 403) throw new Forbidden('You are not authorized for this game operation.')
    if (response.status === 409 && method === 'DELETE')
      throw new Error('Reload the game. A participant with recorded entries cannot be deleted.')
    if (response.status === 409) throw new Error('The game changed elsewhere. Reload and try again.')
    throw new Error('The API request failed.')
  }
  if (response.status === 204) return undefined as T
  return await response.json() as T
}

export function formatGameDate(game: Game): string {
  return new Intl.DateTimeFormat(undefined, {
    timeZone: game.timeZoneId,
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  }).format(new Date(game.startedAt))
}

type ImmediateGameProps = {
  groupName: string
}

export function ImmediateGame({ groupName }: ImmediateGameProps) {
  const [configuration] = useState(() => readAuthConfig(import.meta.env, window.location.origin))
  const [session, setSession] = useState<AuthSession | null>(null)
  const [error, setError] = useState(() => !configuration.valid
    ? configuration.message
    : !configuration.config.apiScope
      ? 'Configure VITE_POKER_API_SCOPE before using games.'
      : '')
  const [notice, setNotice] = useState('')
  const [busy, setBusy] = useState(false)
  const [groups, setGroups] = useState<Group[]>([])
  const [selectedGroupId, setSelectedGroupId] = useState('')
  const [profiles, setProfiles] = useState<Profile[]>([])
  const [access, setAccess] = useState<Access>()
  const [games, setGames] = useState<Game[]>([])
  const [expenseReversal, setExpenseReversal] = useState<{ gameId: string; version: number }>()
  const [adjustmentReversals, setAdjustmentReversals] = useState<Record<string, number>>({})
  const [selectedGameId, setSelectedGameId] = useState('')
  const [sectionSelection, setSectionSelection] = useState<{
    context: string
    section: GameSection
  }>()
  const [hiddenExpensesContext, setHiddenExpensesContext] = useState<string>()
  const [hiddenReversalsContext, setHiddenReversalsContext] = useState<string>()
  const [participantId, setParticipantId] = useState('')
  const [makeHost, setMakeHost] = useState(false)
  const [dialogOpen, setDialogOpen] = useState(false)
  const sessionGeneration = useRef(0)
  const lastCreated = useRef('')
  const selectedGameIdRef = useRef('')
  const realtimeRef = useRef<RealtimeConnection | null>(null)

  useEffect(() => {
    selectedGameIdRef.current = selectedGameId
  }, [selectedGameId])

  useEffect(() => {
    let active = true
    let unsubscribe: (() => void) | undefined
    if (!configuration.valid || !configuration.config.apiScope) return
    void getAuthSession(configuration.config).then(current => {
      if (!active) return
      unsubscribe = current.subscribe(failure => {
        if (failure) setError('Identity synchronization failed. Reload and sign in again.')
        if (!current.signedIn || current.syncing) {
          sessionGeneration.current += 1
          setGroups([])
          setSelectedGroupId('')
          setAccess(undefined)
          setProfiles([])
          setGames([])
          setSelectedGameId('')
          setParticipantId('')
          setMakeHost(false)
          setBusy(false)
          setDialogOpen(false)
          setNotice('')
        }
        setSession(current.signedIn && !current.syncing ? current : null)
      })
    }).catch(() => {
      if (active) setError('Identity setup failed. Return to sign-in and retry.')
    })
    return () => { active = false; sessionGeneration.current += 1; unsubscribe?.() }
  }, [configuration])

  useEffect(() => {
    if (!session) return
    let active = true
    const generation = sessionGeneration.current
    void request<Group[]>(session, '/api/v1/groups/').then(result => {
      if (!active || generation !== sessionGeneration.current) return
      setGroups(result)
      setSelectedGroupId(previous => result.some(group => group.id === previous)
        ? previous : result[0]?.id ?? '')
    }).catch(failure => {
      if (active && generation === sessionGeneration.current)
        setError(failure instanceof Error ? failure.message : 'Could not load groups.')
    })
    return () => { active = false }
  }, [session])

  useEffect(() => {
    if (!session || !selectedGroupId) return
    const currentSession = session
    sessionGeneration.current += 1
    const scopedGeneration = sessionGeneration.current
    let active = true
    let realtime: RealtimeConnection | null = null
    let refreshQueue = Promise.resolve()

    function refreshGroupData() {
      const refresh = refreshQueue.then(async () => {
        if (!active || scopedGeneration !== sessionGeneration.current) return
        const beforeRead = lastCreated.current
        const [currentGroups, currentGames, currentAccess] = await Promise.all([
          request<Group[]>(currentSession, '/api/v1/groups/'),
          request<Game[]>(currentSession, `/api/v1/groups/${selectedGroupId}/games`),
          request<Access>(currentSession, `/api/v1/groups/${selectedGroupId}/access`).then(result => {
            if (active && scopedGeneration === sessionGeneration.current) setAccess(result)
            return result
          }).catch(() => {
            if (active && scopedGeneration === sessionGeneration.current) setAccess(undefined)
            return undefined
          }),
        ])
        if (!active || scopedGeneration !== sessionGeneration.current) return
        setGroups(currentGroups)
        const created = beforeRead !== lastCreated.current ? lastCreated.current : undefined
        setGames(previous => mergeGames(previous, currentGames, created))
        setSelectedGameId(previous => previous === created || currentGames.some(game => game.id === previous)
          ? previous : currentGames[0]?.id ?? '')
        if (!currentAccess || currentAccess.role === 'Player') {
          setProfiles([])
          setDialogOpen(false)
          return
        }
        try {
          const profiles = await request<Profile[]>(currentSession, `/api/v1/groups/${selectedGroupId}/profiles`)
          if (active && scopedGeneration === sessionGeneration.current) setProfiles(profiles)
        } catch (failure) {
          if (active && scopedGeneration === sessionGeneration.current) setProfiles([])
          if (!(failure instanceof Forbidden)) throw failure
        }
      })
      refreshQueue = refresh.catch(() => {})
      return refresh
    }

    void refreshGroupData().catch(failure => {
      if (active && scopedGeneration === sessionGeneration.current)
        setError(failure instanceof Error ? failure.message : 'Could not load group data.')
    })

    void connectRealtime(
      currentSession,
      selectedGroupId,
      () => selectedGameIdRef.current || null,
      refreshGroupData,
      async () => {
        if (!active || scopedGeneration !== sessionGeneration.current) return
        sessionGeneration.current += 1
        const revocationGeneration = sessionGeneration.current
        setAccess(undefined)
        setProfiles([])
        setGames([])
        setSelectedGameId('')
        setParticipantId('')
        setMakeHost(false)
        setNotice('')
        setBusy(false)
        setDialogOpen(false)
        setError('Your group access changed or live updates were interrupted. The available groups were refreshed.')
        setSelectedGroupId('')
        try {
          const currentGroups = await request<Group[]>(currentSession, '/api/v1/groups/')
          if (revocationGeneration !== sessionGeneration.current) return
          setGroups(currentGroups)
        } catch {
          if (revocationGeneration !== sessionGeneration.current) return
          setGroups([])
          setError('Your group access changed, but the available groups could not be refreshed.')
        }
      },
      () => {
        if (active && scopedGeneration === sessionGeneration.current)
          setError('Live updates are unavailable. Reload to synchronize current data.')
      },
    ).then(connection => {
      if (!active) {
        void connection.stop()
        return
      }
      realtime = connection
      realtimeRef.current = connection
      void connection.setGame(selectedGameIdRef.current || null).catch(() => {
        setError('The selected game could not be subscribed to for live updates.')
      })
    }).catch(failure => {
      if (active && scopedGeneration === sessionGeneration.current)
        setError(failure instanceof Error ? failure.message : 'Could not connect live updates.')
    })

    return () => {
      active = false
      if (realtimeRef.current === realtime) realtimeRef.current = null
      if (realtime) void realtime.stop()
    }
  }, [session, selectedGroupId])

  useEffect(() => {
    void realtimeRef.current?.setGame(selectedGameId || null).catch(() => {
      setError('The selected game could not be subscribed to for live updates.')
    })
  }, [selectedGameId])

  async function perform(action: (isCurrent: () => boolean) => Promise<void>) {
    const generation = sessionGeneration.current
    const isCurrent = () => generation === sessionGeneration.current
    setBusy(true)
    setError('')
    setNotice('')
    try {
      await action(isCurrent)
    } catch (failure) {
      if (isCurrent()) setError(failure instanceof Error ? failure.message : 'The operation failed.')
    } finally {
      if (isCurrent()) setBusy(false)
    }
  }

  async function createGame() {
    if (!session || !selectedGroupId) return
    await perform(async isCurrent => {
      const group = groups.find(item => item.id === selectedGroupId)
      const created = await request<Game>(
        session,
        `/api/v1/groups/${selectedGroupId}/games`,
        'POST',
        {
          participantProfileIds: [],
          hostProfileId: null,
          expectedGroupVersion: group?.settingsVersion,
        },
      )
      if (!isCurrent()) return
      lastCreated.current = created.id
      setGames(previous => mergeGame(previous, created))
      setSelectedGameId(created.id)
      setNotice('Immediate game created.')
    })
  }

  async function transition(operation: 'end' | 'reopen' | 'archive' | 'restore') {
    if (!session || !selectedGroupId || !selectedGame) return
    setDialogOpen(false)
    await perform(async isCurrent => {
      const updated = await request<Game>(
        session,
        `/api/v1/groups/${selectedGroupId}/games/${selectedGame.id}/transitions`,
        'POST',
        { operation, expectedVersion: selectedGame.rowVersion },
      )
      if (!isCurrent()) return
      setGames(previous => mergeGame(previous, updated))
      setNotice(`Game ${operation}ed.`)
    })
  }

  async function addParticipant(event: FormEvent) {
    event.preventDefault()
    if (!session || !selectedGroupId || !selectedGame || !participantId) return
    await perform(async isCurrent => {
      const updated = await request<Game>(
        session,
        `/api/v1/groups/${selectedGroupId}/games/${selectedGame.id}/participants`,
        'POST',
        {
          profileId: participantId,
          isHost: makeHost,
          expectedVersion: selectedGame.rowVersion,
        },
      )
      if (!isCurrent()) return
      setGames(previous => mergeGame(previous, updated))
      setParticipantId('')
      setMakeHost(false)
      setNotice('Participant added.')
    })
  }

  async function removeParticipant(participantIdToRemove: string) {
    if (!session || !selectedGroupId || !selectedGame) return
    await perform(async isCurrent => {
      const updated = await request<Game>(
        session,
        `/api/v1/groups/${selectedGroupId}/games/${selectedGame.id}/participants/${participantIdToRemove}?expectedVersion=${selectedGame.rowVersion}`,
        'DELETE',
      )
      if (!isCurrent()) return
      setGames(previous => mergeGame(previous, updated))
      setNotice('Participant removed.')
    })
  }

  async function setHost(participantIdToSet: string | null) {
    if (!session || !selectedGroupId || !selectedGame) return
    await perform(async isCurrent => {
      const updated = await request<Game>(
        session,
        `/api/v1/groups/${selectedGroupId}/games/${selectedGame.id}/host`,
        'PUT',
        {
          participantId: participantIdToSet,
          expectedVersion: selectedGame.rowVersion,
        },
      )
      if (!isCurrent()) return
      setGames(previous => mergeGame(previous, updated))
      setNotice(participantIdToSet ? 'Host changed.' : 'Host cleared.')
    })
  }

  function changeGroup(groupId: string) {
    sessionGeneration.current += 1
    setAccess(undefined)
    setProfiles([])
    setGames([])
    setSelectedGameId('')
    setParticipantId('')
    setMakeHost(false)
    setNotice('')
    setBusy(false)
    setDialogOpen(false)
    setSelectedGroupId(groupId)
  }

  const selectedGame = games.find(game => game.id === selectedGameId) ?? null
  const selectedGroup = groups.find(group => group.id === selectedGroupId) ?? null
  const sectionContext = selectedGame && session
    ? JSON.stringify([session.accountKey, selectedGroupId, selectedGame.id])
    : ''
  const expensesAvailable = hiddenExpensesContext !== sectionContext
  const reversalsAvailable = hiddenReversalsContext !== sectionContext
  const availableSections = gameSections.filter(section =>
    (section.id !== 'expenses' || expensesAvailable) &&
    (section.id !== 'adjustments' || !!access) &&
    (section.id !== 'reversals' || reversalsAvailable))
  const requestedSection = sectionSelection?.context === sectionContext
    ? sectionSelection.section
    : 'players'
  const activeSection = availableSections.some(section => section.id === requestedSection)
    ? requestedSection
    : 'players'
  const activeSectionRef = useRef<{ context: string; section: GameSection }>({
    context: '',
    section: 'players',
  })
  const compactSections = useMediaQuery('(max-width:599.95px)')
  const allowed = (operation: components['schemas']['GroupOperation']) =>
    !!access && access.role !== 'Player' && access.allowedOperations.includes(operation)
  const editRoster = allowed('AddPlayersToGames') && selectedGame?.state === 'Active'
  const availableProfiles = selectedGame
    ? profiles.filter(profile =>
      !selectedGame.participants.some(participant => participant.profileId === profile.id))
    : []

  function selectSection(section: GameSection) {
    activeSectionRef.current = { context: sectionContext, section }
    setSectionSelection({ context: sectionContext, section })
  }

  const updateAvailability = useCallback((section: 'expenses' | 'reversals', available: boolean) => {
    const setHidden = section === 'expenses' ? setHiddenExpensesContext : setHiddenReversalsContext
    setHidden(available ? undefined : sectionContext)
    if (!available && activeSectionRef.current.context === sectionContext &&
        activeSectionRef.current.section === section) {
      activeSectionRef.current = { context: sectionContext, section: 'players' }
      setSectionSelection({ context: sectionContext, section: 'players' })
      const compactSelector = document.getElementById('game-section-selector')
      if (compactSelector?.getClientRects().length) compactSelector.focus()
      else document.getElementById('game-tab-players')?.focus()
    }
  }, [sectionContext])

  const updateExpenseAvailability = useCallback((available: boolean) =>
    updateAvailability('expenses', available), [updateAvailability])
  const updateReversalAvailability = useCallback((available: boolean) =>
    updateAvailability('reversals', available), [updateAvailability])

  return (
    <Stack spacing={3}>
      {error && <StatusAlert tone="error" title="Game unavailable">{error}</StatusAlert>}
      {notice && <StatusAlert tone="success" title="Game updated">{notice}</StatusAlert>}
      <Paper sx={{ p: 3 }}>
        <Typography component="h2" variant="h2" sx={{ mb: 2 }}>
          {selectedGroup?.name ?? groupName} · Immediate game
        </Typography>
        <TextField
          select
          label="Group"
          value={selectedGroupId}
          onChange={event => changeGroup(event.target.value)}
          sx={{ minWidth: 280 }}
        >
          {groups.map(group => <MenuItem key={group.id} value={group.id}>{group.name}</MenuItem>)}
        </TextField>
        <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ mt: 2 }}>
          {(!session || allowed('CreateGames')) && <Button variant="contained" onClick={createGame} disabled={!session || busy || !selectedGroupId}>
            Create immediate game
          </Button>}
          {access?.role === 'Player' && <Typography>Read-only game access</Typography>}
          <TextField
            select
            label="Game"
            value={selectedGameId}
            onChange={event => setSelectedGameId(event.target.value)}
            sx={{ minWidth: 260 }}
          >
            {games.map(game => (
              <MenuItem key={game.id} value={game.id}>
                {game.state} · {game.currencyCode} · {formatGameDate(game)}
              </MenuItem>
            ))}
          </TextField>
        </Stack>
      </Paper>

      {selectedGame && (
        <Paper sx={{ p: 3 }}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ justifyContent: 'space-between', alignItems: { sm: 'center' } }}>
            <Typography component="h3" variant="h3">
              {selectedGame.state} · {selectedGame.currencyCode} {selectedGame.buyInAmount}/
              {selectedGame.pointsPerBuyIn} points
            </Typography>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1}>
              {allowed('FinalizeSettlements') && selectedGame.state === 'Active' && (
                <Button variant="contained" onClick={() => setDialogOpen(true)} disabled={busy}>
                  End game
                </Button>
              )}
              {allowed('ReopenSettledGames') && selectedGame.state === 'Finalized' && (
                <Button variant="outlined" onClick={() => transition('reopen')} disabled={busy}>
                  Reopen game
                </Button>
              )}
              {allowed('ArchiveOrDeleteEligibleGames') && selectedGame.state !== 'Archived' && (
                <Button variant="outlined" onClick={() => transition('archive')} disabled={busy}>
                  Archive game
                </Button>
              )}
              {allowed('ArchiveOrDeleteEligibleGames') && selectedGame.state === 'Archived' && (
                <Button variant="outlined" onClick={() => transition('restore')} disabled={busy}>
                  Restore game
                </Button>
              )}
            </Stack>
          </Stack>

          {compactSections ? (
            <TextField
              id="game-section-selector"
              select
              fullWidth
              label="Game section"
              value={activeSection}
              onChange={event => {
                if (isGameSection(event.target.value)) selectSection(event.target.value)
              }}
              sx={{ mt: 2 }}
            >
              {availableSections.map(section => (
                <MenuItem key={section.id} value={section.id}>{section.label}</MenuItem>
              ))}
            </TextField>
          ) : (
            <Tabs
              aria-label="Immediate game sections"
              value={activeSection}
              onChange={(_event, value: string) => {
                if (isGameSection(value)) selectSection(value)
              }}
              selectionFollowsFocus
              variant="scrollable"
              scrollButtons="auto"
              allowScrollButtonsMobile
              sx={{ mt: 2 }}
            >
              {availableSections.map(section => (
                <Tab
                  key={section.id}
                  id={`game-tab-${section.id}`}
                  aria-controls={`game-panel-${section.id}`}
                  value={section.id}
                  label={section.label}
                />
              ))}
            </Tabs>
          )}

          <section
            role="tabpanel"
            id="game-panel-players"
            aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-players'}
            hidden={activeSection !== 'players'}
            tabIndex={activeSection === 'players' ? 0 : -1}
          >
            {session && editRoster && <ParticipantPlansPanel
              key={JSON.stringify(['participant-plans', session.accountKey, selectedGame.groupId, selectedGame.id])}
              game={selectedGame} profiles={profiles} session={session}
              onGame={updated => {
                if (updated.groupId === selectedGroupId)
                  setGames(previous => mergeGame(previous, updated))
              }} />}
            <TableContainer>
              <Table aria-label="Immediate game participants" sx={{ mt: 2 }}>
                <TableHead>
                  <TableRow>
                    <TableCell>Join order</TableCell>
                    <TableCell>Participant</TableCell>
                    <TableCell>Host</TableCell>
                    {editRoster && <TableCell align="right">Action</TableCell>}
                  </TableRow>
                </TableHead>
                <TableBody>
                  {selectedGame.participants.map(participant => (
                    <TableRow key={participant.id}>
                      <TableCell>{participant.joinOrder}</TableCell>
                      <TableCell>{participant.displayName}</TableCell>
                      <TableCell>{participant.isHost ? 'Yes' : 'No'}</TableCell>
                      {editRoster && <TableCell align="right">
                          <Stack direction="row" spacing={0.5} sx={{ justifyContent: 'flex-end' }}>
                            <Tooltip title={`${participant.isHost ? 'Clear' : 'Set'} host for ${participant.displayName}`}>
                              <span>
                                <IconButton
                                  size="small"
                                  aria-label={`${participant.isHost ? 'Clear' : 'Set'} host for ${participant.displayName}`}
                                  onClick={() => setHost(participant.isHost ? null : participant.id)}
                                  disabled={busy}
                                >
                                  {participant.isHost
                                    ? <StarIcon fontSize="small" />
                                    : <StarBorderIcon fontSize="small" />}
                                </IconButton>
                              </span>
                            </Tooltip>
                            <Tooltip title={`Remove ${participant.displayName} from game`}>
                              <span>
                                <IconButton
                                  size="small"
                                  aria-label={`Remove ${participant.displayName} from game`}
                                  onClick={() => removeParticipant(participant.id)}
                                  disabled={busy}
                                >
                                  <PersonRemoveIcon fontSize="small" />
                                </IconButton>
                              </span>
                            </Tooltip>
                          </Stack>
                      </TableCell>}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>

            {editRoster && (
              <Stack component="form" onSubmit={addParticipant} direction={{ xs: 'column', sm: 'row' }} spacing={1} sx={{ mt: 2 }}>
                <TextField
                  select
                  label="Profile"
                  value={participantId}
                  onChange={event => setParticipantId(event.target.value)}
                  disabled={busy || availableProfiles.length === 0}
                  helperText={availableProfiles.length === 0
                    ? 'All group profiles are already in this game'
                    : undefined}
                  sx={{ minWidth: 220 }}
                >
                  {availableProfiles.map(profile => (
                    <MenuItem key={profile.id} value={profile.id}>{profile.displayName}</MenuItem>
                  ))}
                </TextField>
                <FormControlLabel
                  control={
                    <Checkbox
                      checked={makeHost}
                      onChange={event => setMakeHost(event.target.checked)}
                    />
                  }
                  label="Make this participant the host"
                />
                <Button
                  type="submit"
                  variant="outlined"
                  disabled={busy || !participantId || availableProfiles.length === 0}
                >
                  Add participant
                </Button>
              </Stack>
            )}
          </section>

          {session && (
            <>
              <section
                role="tabpanel"
                id="game-panel-buy-ins"
                aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-buy-ins'}
                hidden={activeSection !== 'buy-ins'}
                tabIndex={activeSection === 'buy-ins' ? 0 : -1}
              >
                <BuyInPanel
                  key={JSON.stringify(['buy-ins', session.accountKey, selectedGame.groupId, selectedGame.id])}
                  game={selectedGame}
                  session={session}
                  onGame={updated => {
                    if (updated.groupId === selectedGroupId)
                      setGames(previous => previous.map(game => game.id === updated.id &&
                        game.rowVersion <= updated.rowVersion ? updated : game))
                  }}
                />
              </section>
              <section
                role="tabpanel"
                id="game-panel-returns"
                aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-returns'}
                hidden={activeSection !== 'returns'}
                tabIndex={activeSection === 'returns' ? 0 : -1}
              >
                <ReturnsPanel
                  key={JSON.stringify(['returns', session.accountKey, selectedGame.groupId, selectedGame.id])}
                  game={selectedGame}
                  session={session}
                  onGame={updated => {
                    if (updated.groupId === selectedGroupId)
                      setGames(previous => previous.map(game => game.id === updated.id &&
                        game.rowVersion <= updated.rowVersion ? updated : game))
                  }}
                />
              </section>
              <section
                role="tabpanel"
                id="game-panel-expenses"
                aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-expenses'}
                hidden={activeSection !== 'expenses' || !expensesAvailable}
                tabIndex={activeSection === 'expenses' ? 0 : -1}
              >
                <ExpensesPanel
                  key={JSON.stringify(['expenses', session.accountKey, selectedGame.groupId, selectedGame.id])}
                  game={selectedGame}
                  session={session}
                  reversalVersion={expenseReversal?.gameId === selectedGame.id ? expenseReversal.version : undefined}
                  onAvailabilityChange={updateExpenseAvailability}
                  onGame={updated => {
                    if (updated.groupId === selectedGroupId)
                      setGames(previous => previous.map(game => game.id === updated.id &&
                        game.rowVersion <= updated.rowVersion ? updated : game))
                  }}
                />
              </section>
              <section
                role="tabpanel"
                id="game-panel-adjustments"
                aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-adjustments'}
                hidden={activeSection !== 'adjustments'}
                tabIndex={activeSection === 'adjustments' ? 0 : -1}
              >
                {availableSections.some(section => section.id === 'adjustments') && <AdjustmentsPanel
                  key={JSON.stringify(['adjustments', session.accountKey, selectedGame.groupId, selectedGame.id])}
                  game={selectedGame}
                  session={session}
                  reversalVersion={adjustmentReversals[sectionContext]}
                  onGame={updated => {
                    if (updated.groupId === selectedGroupId)
                      setGames(previous => previous.map(game => game.id === updated.id &&
                        game.rowVersion <= updated.rowVersion ? updated : game))
                  }}
                />}
              </section>
              <section
                role="tabpanel"
                id="game-panel-reversals"
                aria-labelledby={compactSections ? 'game-section-selector' : 'game-tab-reversals'}
                hidden={activeSection !== 'reversals' || !reversalsAvailable}
                tabIndex={activeSection === 'reversals' ? 0 : -1}
              >
                <ReversalsPanel
                  onAvailabilityChange={updateReversalAvailability}
                  key={JSON.stringify(['reversals', session.accountKey, selectedGame.groupId, selectedGame.id])}
                  onExpenseReversed={version => setExpenseReversal({ gameId: selectedGame.id, version })}
                  onReversed={version => setAdjustmentReversals(previous => ({
                    ...previous,
                    [sectionContext]: Math.max(previous[sectionContext] ?? 0, version),
                  }))}
                  game={selectedGame}
                  session={session}
                  onGame={updated => {
                    if (updated.groupId === selectedGroupId)
                      setGames(previous => previous.map(game => game.id === updated.id &&
                        game.rowVersion <= updated.rowVersion ? updated : game))
                  }}
                />
              </section>
            </>
          )}
        </Paper>
      )}

      <ConfirmDialog
        open={dialogOpen && allowed('FinalizeSettlements')}
        title="End this game?"
        description="At least two participants are required. Ending requires an explicit confirmation in this UI."
        onCancel={() => setDialogOpen(false)}
        onConfirm={() => transition('end')}
      />
    </Stack>
  )
}
