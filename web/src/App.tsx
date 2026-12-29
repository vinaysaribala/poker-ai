import { lazy, Suspense, useState } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { AppShell } from './components/AppShell'
import { GroupOverview } from './pages/GroupOverview'
import { ImmediateGame } from './pages/ImmediateGame'
import { PrototypeStates } from './pages/PrototypeStates'
import { FinancialPatterns } from './pages/FinancialPatterns'

const IdentitySpike = lazy(() => import('./pages/IdentitySpike'))
const GroupSettingsPage = lazy(() => import('./pages/GroupSettings').then(module => ({ default: module.GroupSettingsPage })))
const InvitationsPage = lazy(() => import('./pages/Invitations'))

export default function App() {
  const [groupName, setGroupName] = useState('Friday Night')
  const groups = ['Friday Night', 'Family Table']

  return (
    <Routes>
      <Route path="/invitations" element={<AppShell title="Accept invitation">
        <Suspense fallback={<p role="status">Loading invitations...</p>}><InvitationsPage /></Suspense>
      </AppShell>} />
      <Route
        path="/groups"
        element={<AppShell title="Groups"><Suspense fallback={<p role="status">Loading group settings…</p>}><GroupSettingsPage /></Suspense></AppShell>}
      />
      <Route
        path="/"
        element={
          <AppShell
            title="Poker AI"
            groupName={groupName}
            groups={groups}
            onGroupChange={setGroupName}
          >
            <GroupOverview groupName={groupName} />
          </AppShell>
        }
      />
      <Route
        path="/games/immediate"
        element={
          <AppShell
            title="Current game"
            groupName={groupName}
            groups={groups}
            onGroupChange={setGroupName}
          >
            <ImmediateGame key={groupName} groupName={groupName} />
          </AppShell>
        }
      />
      <Route
        path="/states"
        element={
          <AppShell
            title="Prototype states"
            groupName={groupName}
            groups={groups}
            onGroupChange={setGroupName}
          >
            <PrototypeStates />
          </AppShell>
        }
      />
      <Route
        path="/financial-patterns"
        element={
          <AppShell
            title="Financial patterns"
            groupName={groupName}
            groups={groups}
            onGroupChange={setGroupName}
          >
            <FinancialPatterns />
          </AppShell>
        }
      />
      {['/sign-in', '/auth/callback'].map((path) => (
        <Route
          key={path}
          path={path}
          element={
            <AppShell title="Identity spike">
              <Suspense fallback={<p role="status">Loading identity spike…</p>}>
                <IdentitySpike />
              </Suspense>
            </AppShell>
          }
        />
      ))}
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
