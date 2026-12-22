import {
  AppBar,
  Box,
  Button,
  Container,
  Drawer,
  IconButton,
  List,
  ListItemButton,
  ListItem,
  ListItemText,
  MenuItem,
  Select,
  Toolbar,
  Typography,
} from '@mui/material'
import MenuIcon from '@mui/icons-material/Menu'
import type { PropsWithChildren, ReactNode } from 'react'
import { useState } from 'react'
import { NavLink, useLocation } from 'react-router-dom'

type AppShellProps = PropsWithChildren<{
  title: string
  actions?: ReactNode
  groupName?: string
  groups?: string[]
  onGroupChange?: (groupName: string) => void
}>

export function AppShell({
  title,
  actions,
  groupName,
  groups = [],
  onGroupChange,
  children,
}: AppShellProps) {
  const [mobileNavOpen, setMobileNavOpen] = useState(false)
  const location = useLocation()
  const navItems = [
    { label: 'Overview', to: '/' },
    { label: 'Group settings', to: '/groups' },
    { label: 'Current game', to: '/games/immediate' },
    { label: 'Financial patterns', to: '/financial-patterns' },
    { label: 'Identity spike', to: '/sign-in' },
    { label: 'UI states', to: '/states' },
  ]

  const nav = (
    <List aria-label="Primary navigation">
      {navItems.map((item) => (
        <ListItem key={item.to} disablePadding>
          <ListItemButton
            component={NavLink}
            to={item.to}
            selected={location.pathname === item.to}
            onClick={() => setMobileNavOpen(false)}
          >
            <ListItemText primary={item.label} />
          </ListItemButton>
        </ListItem>
      ))}
    </List>
  )

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar position="static" color="transparent" elevation={0}>
        <Toolbar sx={{ minHeight: 72, borderBottom: 1, borderColor: 'divider', gap: 1 }}>
          <IconButton
            aria-label="Open navigation"
            onClick={() => setMobileNavOpen(true)}
            sx={{ display: { xs: 'inline-flex', md: 'none' } }}
          >
            <MenuIcon />
          </IconButton>
          <Box sx={{ flexGrow: 1, minWidth: 0 }}>
            <Typography component="h1" variant="h1" noWrap>
              {title}
            </Typography>
          </Box>
          {groupName && onGroupChange && (
            <Select
              aria-label="Current group"
              value={groupName}
              size="small"
              onChange={(event) => onGroupChange(event.target.value)}
              sx={{ minWidth: { xs: 132, sm: 180 } }}
            >
              {groups.map((group) => (
                <MenuItem key={group} value={group}>
                  {group}
                </MenuItem>
              ))}
            </Select>
          )}
          <Box sx={{ display: { xs: 'none', sm: 'block' } }}>{actions}</Box>
        </Toolbar>
      </AppBar>
      <Box sx={{ display: 'flex' }}>
        <Box
          component="aside"
          aria-label="Sidebar"
          sx={{
            display: { xs: 'none', md: 'block' },
            width: 220,
            flexShrink: 0,
            borderRight: 1,
            borderColor: 'divider',
            bgcolor: 'background.paper',
          }}
        >
          {nav}
        </Box>
        <Container component="main" maxWidth="lg" sx={{ py: { xs: 3, md: 5 }, flexGrow: 1 }}>
          {actions && (
            <Box sx={{ display: { xs: 'block', sm: 'none' }, mb: 2 }}>{actions}</Box>
          )}
          {children}
        </Container>
      </Box>
      <Drawer
        open={mobileNavOpen}
        onClose={() => setMobileNavOpen(false)}
        ModalProps={{ keepMounted: true }}
      >
        <Box sx={{ width: 280 }} role="navigation" aria-label="Mobile navigation">
          <Toolbar>
            <Typography component="p" variant="h3" sx={{ flexGrow: 1 }}>
              Poker AI
            </Typography>
            <Button onClick={() => setMobileNavOpen(false)}>Close</Button>
          </Toolbar>
          {nav}
        </Box>
      </Drawer>
    </Box>
  )
}
