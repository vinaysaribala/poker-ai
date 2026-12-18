import { Alert } from '@mui/material'

type StatusAlertProps = {
  tone: 'success' | 'info' | 'warning' | 'error'
  title: string
  children: React.ReactNode
}

export function StatusAlert({ tone, title, children }: StatusAlertProps) {
  return (
    <Alert severity={tone} aria-live="polite" sx={{ alignItems: 'flex-start' }}>
      <strong>{title}</strong>
      <span style={{ display: 'block', marginTop: 4 }}>{children}</span>
    </Alert>
  )
}
