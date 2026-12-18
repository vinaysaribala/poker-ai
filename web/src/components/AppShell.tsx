import { AppBar, Box, Container, Toolbar, Typography } from '@mui/material'
import type { PropsWithChildren, ReactNode } from 'react'

type AppShellProps = PropsWithChildren<{
  title: string
  actions?: ReactNode
}>

export function AppShell({ title, actions, children }: AppShellProps) {
  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar position="static" color="transparent" elevation={0}>
        <Toolbar sx={{ minHeight: 72, borderBottom: 1, borderColor: 'divider' }}>
          <Typography component="h1" variant="h1" sx={{ flexGrow: 1 }}>
            {title}
          </Typography>
          {actions}
        </Toolbar>
      </AppBar>
      <Container component="main" maxWidth="lg" sx={{ py: { xs: 3, md: 5 } }}>
        {children}
      </Container>
    </Box>
  )
}
