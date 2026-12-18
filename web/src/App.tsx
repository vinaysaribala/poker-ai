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
import { AppShell } from './components/AppShell'
import { ConfirmDialog } from './components/ConfirmDialog'
import { StatusAlert } from './components/StatusAlert'

const syntheticRows = [
  { name: 'Alex', buyIns: '10.00 USD', result: '+30.00 USD' },
  { name: 'Sam', buyIns: '10.00 USD', result: '-15.00 USD' },
  { name: 'Jordan', buyIns: '10.00 USD', result: '-15.00 USD' },
]

export default function App() {
  const [dialogOpen, setDialogOpen] = useState(false)
  const [playerName, setPlayerName] = useState('')

  return (
    <AppShell
      title="Poker AI design system"
      actions={
        <Button variant="contained" onClick={() => setDialogOpen(true)}>
          Open confirmation
        </Button>
      }
    >
      <Stack spacing={3}>
        <StatusAlert tone="info" title="Synthetic design review">
          All values below are synthetic. This showcase does not submit or calculate
          financial state.
        </StatusAlert>

        <Grid container spacing={3}>
          <Grid size={{ xs: 12, md: 5 }}>
            <Paper sx={{ p: 3 }}>
              <Typography component="h2" variant="h2" sx={{ mb: 2 }}>
                Accessible entry
              </Typography>
              <TextField
                label="Player name"
                value={playerName}
                onChange={(event) => setPlayerName(event.target.value)}
                helperText="Synthetic input for focus and keyboard review"
              />
            </Paper>
          </Grid>
          <Grid size={{ xs: 12, md: 7 }}>
            <Paper sx={{ p: 3 }}>
              <Typography component="h2" variant="h2" sx={{ mb: 2 }}>
                Responsive table
              </Typography>
              <Table aria-label="Synthetic player results">
                <TableHead>
                  <TableRow>
                    <TableCell>Player</TableCell>
                    <TableCell>Buy-ins</TableCell>
                    <TableCell>Result</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {syntheticRows.map((row) => (
                    <TableRow key={row.name}>
                      <TableCell>{row.name}</TableCell>
                      <TableCell>{row.buyIns}</TableCell>
                      <TableCell>{row.result}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Paper>
          </Grid>
        </Grid>
      </Stack>

      <ConfirmDialog
        open={dialogOpen}
        title="Confirm synthetic action"
        description="This demonstrates the accessible confirmation pattern and does not change data."
        onCancel={() => setDialogOpen(false)}
        onConfirm={() => setDialogOpen(false)}
      />
    </AppShell>
  )
}
