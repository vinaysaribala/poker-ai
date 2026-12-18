import { Button, Grid, Paper, Stack, Typography } from '@mui/material'
import GroupsIcon from '@mui/icons-material/Groups'
import TableRestaurantIcon from '@mui/icons-material/TableRestaurant'
import { Link as RouterLink } from 'react-router-dom'
import { StatusAlert } from '../components/StatusAlert'

type GroupOverviewProps = {
  groupName: string
}

export function GroupOverview({ groupName }: GroupOverviewProps) {
  return (
    <Stack spacing={3}>
      <StatusAlert tone="info" title="Synthetic prototype">
        Group context is illustrative only and does not imply authorization.
      </StatusAlert>
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, md: 7 }}>
          <Paper sx={{ p: 3 }}>
            <Stack spacing={2}>
              <GroupsIcon color="primary" aria-hidden="true" />
              <Typography component="h2" variant="h2">
                {groupName}
              </Typography>
              <Typography>
                4 synthetic members · USD · 10.00 buy-in / 200 points
              </Typography>
              <Button
                component={RouterLink}
                to="/games/immediate"
                variant="contained"
              >
                Open immediate game
              </Button>
            </Stack>
          </Paper>
        </Grid>
        <Grid size={{ xs: 12, md: 5 }}>
          <Paper sx={{ p: 3 }}>
            <TableRestaurantIcon color="primary" aria-hidden="true" />
            <Typography component="h2" variant="h3" sx={{ mt: 1, mb: 1 }}>
              Today
            </Typography>
            <Typography>No recorded games yet.</Typography>
          </Paper>
        </Grid>
      </Grid>
    </Stack>
  )
}
