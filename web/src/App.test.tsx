import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import App from './App'
import { theme } from './theme'

function renderApp() {
  return render(
    <ThemeProvider theme={theme}>
      <MemoryRouter>
        <App />
      </MemoryRouter>
    </ThemeProvider>,
  )
}

describe('UX-02 application prototype', () => {
  it('renders group context and the immediate-game route', async () => {
    const user = userEvent.setup()
    renderApp()

    expect(screen.getByRole('heading', { name: 'Poker AI' })).toBeVisible()
    expect(screen.getByRole('heading', { name: 'Friday Night' })).toBeVisible()

    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    expect(
      screen.getByRole('heading', { name: 'Friday Night · Immediate game' }),
    ).toBeVisible()
    expect(
      screen.getByRole('table', { name: 'Immediate game participants' }),
    ).toBeVisible()
  })

  it('supports keyboard activation of the game confirmation dialog', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    const trigger = screen.getByRole('button', { name: 'Review open game' })
    trigger.focus()
    await user.keyboard('{Enter}')

    expect(
      screen.getByRole('dialog', { name: 'Open synthetic game?' }),
    ).toBeVisible()
  })

  it('renders explicit loading, empty and error states', async () => {
    const user = userEvent.setup()
    renderApp()

    await user.click(screen.getByRole('link', { name: 'UI states' }))

    expect(screen.getByRole('heading', { name: 'Explicit data states' })).toBeVisible()
    expect(screen.getByText('Loading')).toBeVisible()
    expect(screen.getAllByRole('alert')).toHaveLength(2)
    expect(screen.getByText('Empty')).toBeVisible()
    expect(screen.getByText('Error')).toBeVisible()
  })

  it('adds the entered participant to the synthetic roster', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    await user.type(screen.getByRole('textbox', { name: 'Participant name' }), 'Casey')
    await user.click(screen.getByRole('button', { name: 'Add synthetic participant' }))

    expect(screen.getByRole('cell', { name: 'Casey' })).toBeVisible()
    expect(screen.getByRole('textbox', { name: 'Participant name' })).toHaveValue('')
  })

  it('reset the active draft when the group changes', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    await user.type(screen.getByRole('textbox', { name: 'Participant name' }), 'Casey')
    await user.click(screen.getByRole('combobox', { name: 'Current group' }))
    await user.click(screen.getByRole('option', { name: 'Family Table' }))

    expect(
      screen.getByRole('heading', { name: 'Family Table · Immediate game' }),
    ).toBeVisible()
    expect(screen.getByRole('textbox', { name: 'Participant name' })).toHaveValue('')
  })

  it('shows separate outcomes for cancel and confirm', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    await user.click(screen.getByRole('button', { name: 'Review open game' }))
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.getByText('Opening cancelled')).toBeVisible()
    await waitFor(() =>
      expect(
        screen.queryByRole('dialog', { name: 'Open synthetic game?' }),
      ).not.toBeInTheDocument(),
    )

    await user.click(screen.getByRole('button', { name: 'Review open game' }))
    await user.click(screen.getByRole('button', { name: 'Confirm' }))
    expect(screen.getByText('Synthetic game opened')).toBeVisible()
  })
})
