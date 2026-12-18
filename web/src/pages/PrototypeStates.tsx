import { Grid, Paper, Skeleton, Stack, Typography } from '@mui/material'
import { StatusAlert } from '../components/StatusAlert'

export function PrototypeStates() {
  return (
    <Stack spacing={3}>
      <Typography component="h2" variant="h2">
        Explicit data states
      </Typography>
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 4 }}>
          <Paper sx={{ p: 3 }}>
            <Typography component="h3" variant="h3" sx={{ mb: 2 }}>
              Loading
            </Typography>
            <Skeleton variant="text" width="80%" />
            <Skeleton variant="rectangular" height={80} sx={{ mt: 1 }} />
          </Paper>
        </Grid>
        <Grid size={{ xs: 12, md: 4 }}>
          <Paper sx={{ p: 3 }}>
            <Typography component="h3" variant="h3" sx={{ mb: 2 }}>
              Empty
            </Typography>
            <StatusAlert tone="info" title="No games">
              Start by opening an immediate game in this synthetic group.
            </StatusAlert>
          </Paper>
        </Grid>
        <Grid size={{ xs: 12, md: 4 }}>
          <Paper sx={{ p: 3 }}>
            <Typography component="h3" variant="h3" sx={{ mb: 2 }}>
              Error
            </Typography>
            <StatusAlert tone="error" title="Could not load">
              Refresh the prototype or return to the group overview.
            </StatusAlert>
          </Paper>
        </Grid>
      </Grid>
    </Stack>
  )
}
