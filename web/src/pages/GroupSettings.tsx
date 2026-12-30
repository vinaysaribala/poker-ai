import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Button, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material'
import { Link } from 'react-router-dom'
import type { components } from '../../../contracts/generated/poker-api-v1'
import { getAuthSession, type AuthSession } from '../auth/authClient'
import { readAuthConfig } from '../auth/authConfig'
import { StatusAlert } from '../components/StatusAlert'
import { InvitationManager } from './InvitationManager'
import { ClaimManager, ClaimProfile } from './ProfileClaims'
import { OwnershipTransfers } from './OwnershipTransfers'
import { connectRealtime, type RealtimeConnection } from '../realtime/realtimeClient'

type Group = components['schemas']['GroupSettings']
type Profile = components['schemas']['GroupProfile']
type Access = components['schemas']['GroupAccessView']
type SettingsRequest = components['schemas']['UpdateGroupSettingsRequest']

type Form = {
  name: string
  currencyCode: string
  timeZoneId: string
  amount: string
  points: string
}

function formFrom(group: Group): Form {
  return {
    name: group.name,
    currencyCode: group.currencyCode,
    timeZoneId: group.timeZoneId,
    amount: String(group.defaultBuyInAmount),
    points: String(group.defaultPointsPerBuyIn),
  }
}

async function request<T>(session: AuthSession, path: string, method = 'GET', body?: object): Promise<T> {
  let token: string
  try { token = await session.getAccessToken() }
  catch { throw new Error('Could not obtain an API token. Sign out and sign in again after configuring API access.') }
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
  } catch { throw new Error('The API could not be reached. Check the API connection and try again.') }
  if (!response.ok) {
    const message = response.status === 400 ? 'Check the values and try again.'
      : response.status === 401 ? 'Your API session is not valid. Sign in again.'
      : response.status === 403 ? 'You are not authorized to make this change.'
      : response.status === 404 ? 'This group or profile is no longer available.'
      : response.status === 409 ? 'This record changed elsewhere. Reload the page and try again.'
      : 'The API request failed. Check the API connection and try again.'
    throw new Error(message)
  }
  try { return await response.json() as T }
  catch { throw new Error('The API returned an invalid response. Try again or check the API configuration.') }
}

export function GroupSettingsPage() {
  const [configuration] = useState(() => readAuthConfig(import.meta.env, window.location.origin))
  const [session, setSession] = useState<AuthSession | null>(null)
  const [accountKey, setAccountKey] = useState<string>()
  const [initializing, setInitializing] = useState(() => configuration.valid && !!configuration.config.apiScope)
  const [error, setError] = useState(() => !configuration.valid ? configuration.message
    : !configuration.config.apiScope ? 'Configure VITE_POKER_API_SCOPE and the API authentication settings before using groups.' : '')
  const [notice, setNotice] = useState('')
  const sessionGeneration = useRef(0)
  const [busy, setBusy] = useState(false)
  const [groups, setGroups] = useState<Group[]>([])
  const [groupsAvailable, setGroupsAvailable] = useState(false)
  const [selectedId, setSelectedId] = useState('')
  const [group, setGroup] = useState<Group | null>(null)
  const groupSnapshot = useRef<Group | null>(null)
  const formDirty = useRef(false)
  const [access, setAccess] = useState<Access | null>(null)
  const [profiles, setProfiles] = useState<Profile[]>([])
  const [form, setForm] = useState<Form | null>(null)
  const [newName, setNewName] = useState('')
  const [newZone, setNewZone] = useState(() => Intl.DateTimeFormat().resolvedOptions().timeZone || '')
  const [profileName, setProfileName] = useState('')
  const [editingProfile, setEditingProfile] = useState('')

  useEffect(() => { groupSnapshot.current = group }, [group])

  useEffect(() => {
    let active = true
    let unsubscribe: (() => void) | undefined
    if (!configuration.valid || !configuration.config.apiScope) return
    let previousAccount: string | undefined
    void getAuthSession(configuration.config).then(current => {
      if (!active) return
      unsubscribe = current.subscribe(failure => {
        setInitializing(false)
        if (failure) setError('Identity synchronization failed. Reload and sign in again.')
        const authorized = !failure && current.signedIn && !current.syncing
        if (!authorized || previousAccount !== current.accountKey) {
          sessionGeneration.current += 1
          setGroups([])
          setGroupsAvailable(false)
          setSelectedId('')
          setGroup(null)
          formDirty.current = false
          setAccess(null)
          setProfiles([])
          setProfileName('')
          setEditingProfile('')
          setForm(null)
          setBusy(false)
          setNotice('')
        }
        previousAccount = authorized ? current.accountKey : undefined
        setAccountKey(previousAccount)
        setSession(authorized ? current : null)
      })
    }).catch(() => {
      if (active) {
        setInitializing(false)
        setError('Identity setup failed. Return to sign-in and retry.')
      }
    })
    return () => { active = false; sessionGeneration.current += 1; unsubscribe?.() }
  }, [configuration])

  useEffect(() => {
    if (!session) return
    let active = true
    void request<Group[]>(session, '/api/v1/groups/').then(result => {
      if (!active) return
      setGroups(result)
      setGroupsAvailable(true)
      setSelectedId(previous => result.some(item => item.id === previous) ? previous : result[0]?.id ?? '')
    }).catch(() => {
      if (active) setError('Could not load groups. Check API configuration and sign in again.')
    })
    return () => { active = false }
  }, [session, accountKey])

  useEffect(() => {
    if (!session || !selectedId) return
    const currentSession = session
    let active = true
    let realtime: RealtimeConnection | null = null
    let refreshVersion = 0
    const generation = ++sessionGeneration.current
    const path = `/api/v1/groups/${selectedId}`

    async function refresh() {
      const version = ++refreshVersion
      const [settings, currentAccess] = await Promise.all([
        request<Group>(currentSession, path),
        request<Access>(currentSession, `${path}/access`),
      ])
      const currentProfiles = currentAccess.role === 'Player'
        ? [] : await request<Profile[]>(currentSession, `${path}/profiles`)
      if (!active || generation !== sessionGeneration.current || version !== refreshVersion) return
      const previous = groupSnapshot.current
      const preserveDraft = formDirty.current && previous?.id === settings.id
      const next = preserveDraft ? { ...settings, settingsVersion: previous.settingsVersion } : settings
      if (preserveDraft && previous.settingsVersion !== settings.settingsVersion)
        setError('Group settings changed elsewhere. Reload before saving your draft.')
      groupSnapshot.current = next
      setGroup(next)
      if (!preserveDraft) {
        formDirty.current = false
        setForm(formFrom(settings))
      }
      setAccess(currentAccess)
      setProfiles(currentProfiles)
    }

    function clearAccess() {
      if (!active || generation !== sessionGeneration.current) return
      sessionGeneration.current += 1
      setSelectedId('')
      setGroup(null)
      formDirty.current = false
      setForm(null)
      setAccess(null)
      setProfiles([])
      setEditingProfile('')
      setProfileName('')
      setNotice('')
      setBusy(false)
      setError('Your group access changed or live updates were interrupted. Select a group to synchronize.')
    }

    if (import.meta.env.DEV) {
      void connectRealtime(currentSession, selectedId, () => null, refresh, clearAccess, clearAccess)
        .then(connection => {
          if (!active || generation !== sessionGeneration.current) void connection.stop()
          else realtime = connection
        }).catch(clearAccess)
    } else {
      void refresh().catch(() => {
        if (active && generation === sessionGeneration.current)
          setError('Could not load group settings. Check your access and retry.')
      })
    }
    return () => {
      active = false
      if (generation === sessionGeneration.current) sessionGeneration.current += 1
      void realtime?.stop()
    }
  }, [session, accountKey, selectedId])

  async function perform(action: (isCurrent: () => boolean) => Promise<void>) {
    const generation = sessionGeneration.current
    const isCurrent = () => generation === sessionGeneration.current
    setBusy(true)
    setError('')
    setNotice('')
    try { await action(isCurrent) }
    catch (failure) {
      if (isCurrent()) setError(failure instanceof Error ? failure.message : 'The operation failed.')
    } finally { if (isCurrent()) setBusy(false) }
  }

  async function createGroup(event: FormEvent) {
    event.preventDefault()
    if (!session) return
    await perform(async isCurrent => {
      const created = await request<Group>(session, '/api/v1/groups/', 'POST', { name: newName, timeZoneId: newZone })
      if (!isCurrent()) return
      setGroups(previous => [...previous, created].sort((a, b) => a.name.localeCompare(b.name)))
      setGroupsAvailable(true)
      setGroup(null)
      formDirty.current = false
      setAccess(null)
      setProfiles([])
      setForm(null)
      setSelectedId(created.id)
      setNewName('')
      setNotice('Group created.')
    })
  }

  async function saveSettings(event: FormEvent) {
    event.preventDefault()
    if (!session || !group || !form) return
    if (!/^\d+(\.\d{1,2})?$/.test(form.amount) || !/^\d+$/.test(form.points)) {
      setError('Enter an amount with at most two decimal places and whole points.')
      return
    }
    const input: SettingsRequest = {
      name: form.name, currencyCode: form.currencyCode, timeZoneId: form.timeZoneId,
      defaultBuyInAmount: Number(form.amount), defaultPointsPerBuyIn: Number(form.points),
      playerEntryMode: 'OrganizerOnly', expectedVersion: group.settingsVersion,
    }
    await perform(async isCurrent => {
      const result = await request<Group>(session, `/api/v1/groups/${group.id}`, 'PUT', input)
      if (!isCurrent()) return
      formDirty.current = false
      groupSnapshot.current = result
      setGroup(result)
      setForm(formFrom(result))
      setGroups(previous => previous.map(item => item.id === result.id ? result : item))
      setNotice('Group settings saved.')
    })
  }

  async function saveProfile(event: FormEvent) {
    event.preventDefault()
    if (!session || !group) return
    await perform(async isCurrent => {
      const path = `/api/v1/groups/${group.id}/profiles`
      const current = editingProfile ? profiles.find(profile => profile.id === editingProfile) : null
      if (editingProfile && !current) throw new Error('The profile is no longer available. Reload the group.')
      const saved = await request<Profile>(session, editingProfile ? `${path}/${editingProfile}` : path,
        editingProfile ? 'PUT' : 'POST', { displayName: profileName, expectedVersion: current?.version ?? null })
      if (!isCurrent()) return
      setProfiles(previous => [...previous.filter(item => item.id !== saved.id), saved]
        .sort((a, b) => a.displayName.localeCompare(b.displayName)))
      setProfileName('')
      setEditingProfile('')
      setNotice('Profile saved.')
    })
  }

  const canEdit = !!access?.allowedOperations.includes('ChangeGroupSettings') && !group?.isArchived
  const canManageProfiles = !!access && access.role !== 'Player' && !group?.isArchived
  function updateForm(next: Form) {
    formDirty.current = true
    setForm(next)
  }
  function policyUpdated(groupId: string, expectedVersion: Group['settingsVersion'], updatedVersion: Group['settingsVersion']) {
    const current = groupSnapshot.current
    if (!current || current.id !== groupId || current.settingsVersion !== expectedVersion) {
      setError('Group settings changed while the invitation policy was saved. Reload before saving settings.')
      return
    }
    const updated = { ...current, settingsVersion: updatedVersion }
    groupSnapshot.current = updated
    setGroup(updated)
    setGroups(previous => previous.map(item => item.id === groupId ? updated : item))
  }

  return (
    <Stack spacing={3}>
      {error && <StatusAlert tone="error" title="Group settings">{error}</StatusAlert>}
      {notice && <StatusAlert tone="success" title="Group settings">{notice}</StatusAlert>}
      {initializing && <Typography role="status">Checking identity session…</Typography>}
      {!session && !initializing && <Button component={Link} to="/sign-in">Go to sign-in</Button>}
      {session && (
        <>
          <ClaimProfile key={accountKey} session={session} />
          <Paper component="form" onSubmit={event => void createGroup(event)} sx={{ p: 3 }}>
            <Stack spacing={2}>
              <Typography component="h2" variant="h2">Create group</Typography>
              <TextField label="Group name" value={newName} onChange={event => setNewName(event.target.value)} required slotProps={{ htmlInput: { maxLength: 100 } }} />
              <TextField label="Creator time zone" value={newZone} onChange={event => setNewZone(event.target.value)} required />
              <Typography>Starts with USD 10.00 per 200 points.</Typography>
              <Button type="submit" disabled={busy} variant="contained">Create group</Button>
            </Stack>
          </Paper>
          {!groupsAvailable && !error && <Typography role="status">Loading groups…</Typography>}
          {groupsAvailable && groups.length === 0 && <Typography>No groups yet.</Typography>}
          {groups.length > 0 && (
            <TextField select label="Group" value={selectedId} disabled={busy} onChange={event => {
              setGroup(null); formDirty.current = false; setForm(null); setAccess(null); setProfiles([]); setEditingProfile(''); setProfileName(''); setError(''); setNotice('')
              setSelectedId(event.target.value)
            }}>
              {groups.map(item => <MenuItem key={item.id} value={item.id}>{item.name}</MenuItem>)}
            </TextField>
          )}
          {selectedId && group?.id !== selectedId && !error && <Typography role="status">Loading group settings…</Typography>}
          {group && group.id === selectedId && form && (
            <Paper component="form" onSubmit={event => void saveSettings(event)} sx={{ p: 3 }}>
              <Stack spacing={2}>
                <Typography component="h2" variant="h2">Group settings</Typography>
                <Typography>{access?.role}{group.isArchived ? ' · Archived: read only' : ''}</Typography>
                <TextField label="Name" value={form.name} disabled={!canEdit} onChange={event => updateForm({ ...form, name: event.target.value })} required />
                <TextField select label="Currency" value={form.currencyCode} disabled={!canEdit}
                  onChange={event => updateForm({ ...form, currencyCode: event.target.value, amount: '' })}>
                  <MenuItem value="USD">USD</MenuItem><MenuItem value="INR">INR</MenuItem>
                </TextField>
                <TextField label="Default buy-in amount" value={form.amount} disabled={!canEdit} required
                  helperText="0.01 to 100000, with at most two decimal places."
                  onChange={event => updateForm({ ...form, amount: event.target.value })} slotProps={{ htmlInput: { inputMode: 'decimal' } }} />
                <TextField label="Points per buy-in" value={form.points} disabled={!canEdit} required
                  helperText="A positive even number up to 1000000."
                  onChange={event => updateForm({ ...form, points: event.target.value })} slotProps={{ htmlInput: { inputMode: 'numeric' } }} />
                <TextField label="Group time zone" value={form.timeZoneId} disabled={!canEdit} required
                  helperText="For example, America/New_York."
                  onChange={event => updateForm({ ...form, timeZoneId: event.target.value })} />
                <Typography>Players have read-only access to games they participate in.</Typography>
                <Typography>Currency changes require a new amount and affect future games only.</Typography>
                {canEdit && <Button type="submit" disabled={busy} variant="contained">Save settings</Button>}
              </Stack>
            </Paper>
          )}
          {group?.id === selectedId && access && access.role !== 'Player' && (
            <Paper sx={{ p: 3 }}>
              <Stack spacing={2}>
                <Typography component="h2" variant="h2">Profiles</Typography>
                {profiles.length === 0 && <Typography>No profiles yet.</Typography>}
                {profiles.map(profile => (
                  <Stack key={profile.id} direction="row" spacing={2} sx={{ alignItems: 'center' }}>
                    <Typography>{profile.displayName}</Typography>
                    {canManageProfiles && profile.isAccountless && <Button onClick={() => { setEditingProfile(profile.id); setProfileName(profile.displayName) }}>Edit</Button>}
                  </Stack>
                ))}
                {canManageProfiles && (
                  <Stack component="form" onSubmit={event => void saveProfile(event)} spacing={2}>
                    <TextField label="Profile name" value={profileName} required onChange={event => setProfileName(event.target.value)} />
                    <Button type="submit" disabled={busy} variant="outlined">{editingProfile ? 'Save profile' : 'Create profile'}</Button>
                    {editingProfile && <Button onClick={() => { setEditingProfile(''); setProfileName('') }}>Cancel edit</Button>}
                  </Stack>
                )}
              </Stack>
            </Paper>
          )}
          {group && group.id === selectedId && access?.role === 'Owner' && !group.isArchived &&
            <ClaimManager key={`claims:${accountKey}:${group.id}`} groupId={group.id}
              session={session} profiles={profiles} onRefresh={updated => {
                setProfiles(updated)
                if (editingProfile) { setEditingProfile(''); setProfileName('') }
              }} />}
          {import.meta.env.DEV && group && group.id === selectedId && access && !group.isArchived &&
            <OwnershipTransfers key={`ownership:${accountKey}:${group.id}`} groupId={group.id}
              session={session} isOwner={access.role === 'Owner'} onAccepted={() => {
                sessionGeneration.current += 1
                setSelectedId('')
                setGroup(null)
                formDirty.current = false
                setAccess(null)
                setProfiles([])
                setForm(null)
                setNotice('Ownership accepted. Select the group to refresh your access.')
              }} />}
          {group?.id === selectedId && access?.allowedOperations.includes('ManageMembers') && !group?.isArchived &&
            <InvitationManager key={`${session.accountKey}:${group.id}`} groupId={group.id}
              session={session} profiles={profiles} isOwner={access.role === 'Owner'}
              settingsVersion={group.settingsVersion}
              onPolicyUpdated={(expected, updated) => policyUpdated(group.id, expected, updated)} />}
        </>
      )}
    </Stack>
  )
}
