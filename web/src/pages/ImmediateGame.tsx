import { useState } from 'react'
import {
  Button,
  Grid,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { StatusAlert } from '../components/StatusAlert'

const syntheticPlayers = [
  { name: 'Alex', buyIns: '10.00 USD', status: 'Playing' },
  { name: 'Sam', buyIns: '10.00 USD', status: 'Playing' },
  { name: 'Jordan', buyIns: '0.00 USD', status: 'Not entered' },
]

type ImmediateGameProps = {
  groupName: string
}

export function ImmediateGame({ groupName }: ImmediateGameProps) {
  const [dialogOpen, setDialogOpen] = useState(false)
  const [participant, setParticipant] = useState('')
  const [players, setPlayers] = useState(syntheticPlayers)
  const [outcome, setOutcome] = useState<'opened' | 'cancelled' | null>(null)

  const addParticipant = () => {
    const name = participant.trim()
    if (!name) return

    setPlayers((current) =>
      current.some((player) => player.name.toLowerCase() === name.toLowerCase())
        ? current
        : [
            ...current,
            { name, buyIns: '0.00 USD', status: 'Not entered' },
          ],
    )
    setParticipant('')
  }

  const cancelConfirmation = () => {
    setDialogOpen(false)
    setOutcome('cancelled')
  }

  const confirmOpening = () => {
    setDialogOpen(false)
    setOutcome('opened')
  }

  return (
    <Stack spacing={3}>
      <StatusAlert tone="warning" title="Prototype only">
        Values are synthetic. Opening or confirming this game changes no financial state.
      </StatusAlert>
      {outcome === 'opened' && (
        <StatusAlert tone="success" title="Synthetic game opened">
          The prototype recorded a local confirmation only.
        </StatusAlert>
      )}
      {outcome === 'cancelled' && (
        <StatusAlert tone="info" title="Opening cancelled">
          The synthetic game remains unchanged.
        </StatusAlert>
      )}
      <Paper sx={{ p: 3 }}>
        <Typography component="h2" variant="h2" sx={{ mb: 2 }}>
          {groupName} · Immediate game
        </Typography>
        <Grid container spacing={2}>
          <Grid size={{ xs: 12, md: 6 }}>
            <TextField
              label="Participant name"
              value={participant}
              onChange={(event) => setParticipant(event.target.value)}
              helperText="Synthetic roster entry"
            />
          </Grid>
          <Grid size={{ xs: 12, md: 6 }}>
            <Button
              variant="outlined"
              onClick={addParticipant}
              disabled={!participant.trim()}
              sx={{ width: { xs: '100%', md: 'auto' } }}
            >
              Add synthetic participant
            </Button>
          </Grid>
        </Grid>
        <Table aria-label="Immediate game participants" sx={{ mt: 2 }}>
          <TableHead>
            <TableRow>
              <TableCell>Participant</TableCell>
              <TableCell>Buy-ins</TableCell>
              <TableCell>Status</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {players.map((player) => (
              <TableRow key={player.name}>
                <TableCell>{player.name}</TableCell>
                <TableCell>{player.buyIns}</TableCell>
                <TableCell>{player.status}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Paper>
      <Button variant="contained" onClick={() => setDialogOpen(true)}>
        Review open game
      </Button>
      <ConfirmDialog
        open={dialogOpen}
        title="Open synthetic game?"
        description="This prototype demonstrates the confirmation pattern and does not create or authorize a game."
        onCancel={cancelConfirmation}
        onConfirm={confirmOpening}
      />
    </Stack>
  )
}
