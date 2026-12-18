import { useState } from 'react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { AppShell } from './components/AppShell'
import { GroupOverview } from './pages/GroupOverview'
import { ImmediateGame } from './pages/ImmediateGame'
import { PrototypeStates } from './pages/PrototypeStates'
import { FinancialPatterns } from './pages/FinancialPatterns'

export default function App() {
  const [groupName, setGroupName] = useState('Friday Night')
  const groups = ['Friday Night', 'Family Table']

  return (
    <Routes>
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
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
