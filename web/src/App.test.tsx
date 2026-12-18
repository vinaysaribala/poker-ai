import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { describe, expect, it } from 'vitest'
import App from './App'
import { theme } from './theme'

function renderApp() {
  return render(
    <ThemeProvider theme={theme}>
      <App />
    </ThemeProvider>,
  )
}

describe('UX-01 design system showcase', () => {
  it('renders the synthetic status and table', () => {
    renderApp()

    expect(screen.getByRole('heading', { name: 'Poker AI design system' })).toBeVisible()
    expect(screen.getByRole('table', { name: 'Synthetic player results' })).toBeVisible()
  })

  it('supports keyboard activation of confirmation dialog', async () => {
    const user = userEvent.setup()
    renderApp()

    const trigger = screen.getByRole('button', { name: 'Open confirmation' })
    trigger.focus()
    await user.keyboard('{Enter}')

    expect(
      screen.getByRole('dialog', { name: 'Confirm synthetic action' }),
    ).toBeVisible()
  })

  it('labels the synthetic text field accessibly', () => {
    renderApp()

    expect(screen.getByRole('textbox', { name: 'Player name' })).toBeVisible()
  })
})
