import { render, screen } from '@testing-library/react'
import { ThemeProvider } from '@mui/material'
import { describe, expect, it } from 'vitest'
import { ConfirmDialog } from './ConfirmDialog'
import { StatusAlert } from './StatusAlert'
import { theme } from '../theme'

describe('accessible primitives', () => {
  it('announces status alerts', () => {
    render(
      <ThemeProvider theme={theme}>
        <StatusAlert tone="warning" title="Review required">
          Synthetic warning
        </StatusAlert>
      </ThemeProvider>,
    )

    expect(screen.getByRole('alert')).toHaveTextContent('Review required')
  })

  it('labels confirmation dialog actions', () => {
    render(
      <ThemeProvider theme={theme}>
        <ConfirmDialog
          open
          title="Confirm test"
          description="Synthetic confirmation"
          onConfirm={() => undefined}
          onCancel={() => undefined}
        />
      </ThemeProvider>,
    )

    expect(screen.getByRole('dialog', { name: 'Confirm test' })).toBeVisible()
    expect(screen.getByRole('button', { name: 'Confirm' })).toBeVisible()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeVisible()
  })
})
