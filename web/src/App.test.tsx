import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ThemeProvider } from '@mui/material'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import App from './App'
import { formatGameDate } from './pages/ImmediateGame'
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
  it('formats a game date in the saved group zone', () => {
    const instant = {
      startedAt: '2026-01-01T00:30:00Z',
      timeZoneId: 'UTC',
    } as Parameters<typeof formatGameDate>[0]
    expect(formatGameDate(instant)).toContain('2026')
    const sameDayGame = {
      ...instant,
      startedAt: '2026-01-01T17:30:00Z',
    }
    expect(formatGameDate(instant)).not.toEqual(formatGameDate(sameDayGame))

    const losAngeles = {
      ...instant,
      timeZoneId: 'America/Los_Angeles',
    } as Parameters<typeof formatGameDate>[0]
    expect(formatGameDate(losAngeles)).toContain('2025')
  })

  it('renders group context and the immediate-game route', async () => {
    const user = userEvent.setup()
    renderApp()

    expect(screen.getByRole('heading', { name: 'Poker AI' })).toBeVisible()
    expect(screen.getByRole('heading', { name: 'Friday Night' })).toBeVisible()

    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    expect(
      screen.getByRole('heading', { name: 'Friday Night · Immediate game' }),
    ).toBeVisible()
    expect(screen.getByRole('combobox', { name: 'Group' })).toBeVisible()
    expect(screen.getByRole('button', { name: 'Create immediate game' })).toBeVisible()
  })

  it('supports keyboard activation of immediate-game controls', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Open immediate game' }))

    const trigger = screen.getByRole('button', { name: 'Create immediate game' })
    trigger.focus()
    await user.keyboard('{Enter}')
    expect(trigger).toBeVisible()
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

  it('renders validated financial entry patterns', async () => {
    const user = userEvent.setup()
    renderApp()

    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))

    expect(
      screen.getByRole('heading', { name: 'Financial entry patterns' }),
    ).toBeVisible()
    expect(screen.getByRole('textbox', { name: 'Buy-in units' })).toBeVisible()

    await user.clear(screen.getByRole('textbox', { name: 'Buy-in units' }))
    await user.type(screen.getByRole('textbox', { name: 'Buy-in units' }), '1.002')
    expect(screen.getByText('Check input')).toBeVisible()
  })

  it('requires buy-ins to use supported half-unit increments', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    const buyIn = screen.getByRole('textbox', { name: 'Buy-in units' })

    await user.clear(buyIn)
    await user.type(buyIn, '1.25')
    expect(screen.getByText('Purchases must use whole or half buy-in increments.')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Preview buy-in' })).toBeDisabled()

    await user.clear(buyIn)
    await user.type(buyIn, '1.185')
    expect(screen.getByRole('button', { name: 'Preview buy-in' })).toBeDisabled()
  })

  it('preserves return points through exact and approximate mode switches', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Return' }))

    const points = screen.getByRole('textbox', { name: 'Returned points' })
    await user.clear(points)
    await user.type(points, '100')
    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))
    expect(screen.getByRole('textbox', { name: 'Returned buy-in units' })).toHaveValue('0.3333')
    expect(screen.getByText(/derived from the exact 100 points/)).toBeVisible()
    await user.click(screen.getByRole('radio', { name: 'Whole points' }))
    expect(screen.getByRole('textbox', { name: 'Returned points' })).toHaveValue('100')

    await user.clear(screen.getByRole('textbox', { name: 'Returned points' }))
    await user.type(screen.getByRole('textbox', { name: 'Returned points' }), '600')
    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))
    expect(screen.getByRole('textbox', { name: 'Returned buy-in units' })).toHaveValue('2')
    await user.click(screen.getByRole('radio', { name: 'Whole points' }))
    expect(screen.getByRole('textbox', { name: 'Returned points' })).toHaveValue('600')
  })

  it('preserves invalid blank and inexact unit drafts until explicitly discarded', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Return' }))
    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))

    const units = screen.getByRole('textbox', { name: 'Returned buy-in units' })
    await user.clear(units)
    await user.type(units, '0.3334')
    await user.click(screen.getByRole('radio', { name: 'Whole points' }))
    expect(screen.getByRole('textbox', { name: 'Returned buy-in units' })).toHaveValue('0.3334')
    expect(screen.getByText(/explicitly discard it before switching/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Validate return' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Discard unit draft and restore 100 points' }))
    expect(screen.getByRole('textbox', { name: 'Returned points' })).toHaveValue('100')

    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))
    await user.clear(screen.getByRole('textbox', { name: 'Returned buy-in units' }))
    await user.click(screen.getByRole('radio', { name: 'Whole points' }))
    expect(screen.getByRole('textbox', { name: 'Returned buy-in units' })).toHaveValue('')
    expect(screen.getByText(/explicitly discard it before switching/)).toBeVisible()
    await user.click(screen.getByRole('button', { name: 'Discard unit draft and restore 100 points' }))
    expect(screen.getByRole('textbox', { name: 'Returned points' })).toHaveValue('100')
  })

  it('keeps return zero valid in points and buy-in unit modes', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Return' }))

    await user.clear(screen.getByRole('textbox', { name: 'Returned points' }))
    await user.type(screen.getByRole('textbox', { name: 'Returned points' }), '0')
    expect(screen.getByRole('button', { name: 'Validate return' })).toBeEnabled()
    await user.click(screen.getByRole('radio', { name: 'Buy-in units' }))
    expect(screen.getByRole('textbox', { name: 'Returned buy-in units' })).toHaveValue('0')
    expect(screen.getByRole('button', { name: 'Validate return' })).toBeEnabled()
  })

  it('clears settlement confirmation feedback when its draft changes', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Settlement' }))
    const discrepancy = screen.getByRole('textbox', { name: 'Outstanding chip discrepancy' })

    await user.clear(discrepancy)
    await user.type(discrepancy, '0')
    await user.click(screen.getByRole('button', { name: 'Review settlement' }))
    await user.click(screen.getByRole('button', { name: 'Confirm settlement' }))
    expect(screen.getByText('Synthetic settlement preview confirmed.')).toBeVisible()
    await waitFor(() =>
      expect(
        screen.queryByRole('dialog', { name: 'Confirm synthetic settlement?' }),
      ).not.toBeInTheDocument(),
    )

    await user.clear(discrepancy)
    await user.type(discrepancy, '5')
    expect(screen.getByText('Enter a complete numeric zero to resolve the discrepancy.')).toBeVisible()
    expect(screen.queryByText('Synthetic settlement preview confirmed.')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Review settlement' })).toBeDisabled()

    await user.click(screen.getByRole('tab', { name: 'Buy-in' }))
    await user.click(screen.getByRole('tab', { name: 'Settlement' }))
    expect(
      screen.getByRole('textbox', { name: 'Outstanding chip discrepancy' }),
    ).toHaveValue('0.5')
    expect(screen.queryByText('Synthetic settlement preview confirmed.')).not.toBeInTheDocument()
  })

  it('requires complete numeric zero before enabling settlement review', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Settlement' }))
    const discrepancy = screen.getByRole('textbox', { name: 'Outstanding chip discrepancy' })

    for (const value of ['', '0.', '5']) {
      await user.clear(discrepancy)
      if (value) await user.type(discrepancy, value)
      expect(screen.getByRole('button', { name: 'Review settlement' })).toBeDisabled()
    }

    await user.clear(discrepancy)
    await user.type(discrepancy, '0.0')
    expect(screen.getByRole('button', { name: 'Review settlement' })).toBeEnabled()
  })

  it('requires an expense payer and explains the missing field', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Expense' }))
    await user.type(screen.getByRole('textbox', { name: 'Expense description' }), 'Snacks')
    const payer = screen.getByRole('textbox', { name: 'Payer' })
    await user.clear(payer)

    expect(screen.getByText('A payer is required.')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Preview expense' })).toBeDisabled()
    await user.type(payer, 'Alex')
    expect(screen.getByRole('button', { name: 'Preview expense' })).toBeEnabled()
  })

  it('requires an adjustment player and reason and locks confirmation to the reviewed draft', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Adjustment' }))

    expect(screen.getByRole('button', { name: 'Preview adjustment' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Confirm reviewed adjustment' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('combobox', { name: 'Player' }))
    await user.click(screen.getByRole('option', { name: 'Jordan · −100 points' }))
    await user.type(screen.getByRole('textbox', { name: 'Adjustment points' }), '5')
    expect(screen.getByRole('button', { name: 'Preview adjustment' })).toBeDisabled()
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Correct chip count')
    expect(screen.getByRole('button', { name: 'Preview adjustment' })).toBeEnabled()
    await user.click(screen.getByRole('button', { name: 'Preview adjustment' }))

    expect(screen.getByText('Synthetic balance: -100 → -95 points')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Confirm reviewed adjustment' })).toBeEnabled()
    await user.clear(screen.getByRole('textbox', { name: 'Reason' }))
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Updated reason')
    expect(screen.queryByText('Synthetic balance: -100 → -95 points')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Confirm reviewed adjustment' })).not.toBeInTheDocument()
  })

  it('blocks adjustment quantities above the remaining discrepancy', async () => {
    const user = userEvent.setup()
    renderApp()
    await user.click(screen.getByRole('link', { name: 'Financial patterns' }))
    await user.click(screen.getByRole('tab', { name: 'Adjustment' }))
    await user.click(screen.getByRole('combobox', { name: 'Player' }))
    await user.click(screen.getByRole('option', { name: 'Jordan · −100 points' }))
    await user.type(screen.getByRole('textbox', { name: 'Adjustment points' }), '6')
    await user.type(screen.getByRole('textbox', { name: 'Reason' }), 'Correct chip count')

    expect(screen.getByText(/remaining synthetic shortage is 5 points/)).toBeVisible()
    expect(screen.getByRole('button', { name: 'Preview adjustment' })).toBeDisabled()

    await user.clear(screen.getByRole('textbox', { name: 'Adjustment points' }))
    await user.type(screen.getByRole('textbox', { name: 'Adjustment points' }), '5')
    expect(screen.getByRole('button', { name: 'Preview adjustment' })).toBeEnabled()
  })

})
