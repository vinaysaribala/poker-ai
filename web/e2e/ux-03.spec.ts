import { expect, test } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'

const viewports = [
  { name: 'narrow', width: 320, height: 720 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1280, height: 800 },
]

test('all nine financial entry regressions are covered', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await page.goto('/financial-patterns')

  await expect(
    page.getByRole('heading', { name: 'Financial entry patterns' }),
  ).toBeVisible()

  const buyIn = page.getByRole('textbox', { name: 'Buy-in units' })
  await buyIn.fill('1.25')
  await expect(page.getByText('Purchases must use whole or half buy-in increments.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Preview buy-in' })).toBeDisabled()
  await buyIn.fill('1.185')
  await expect(page.getByRole('button', { name: 'Preview buy-in' })).toBeDisabled()
  await buyIn.fill('1000.5')
  await expect(page.getByRole('button', { name: 'Preview buy-in' })).toBeDisabled()
  await buyIn.fill('1000')
  await expect(page.getByRole('button', { name: 'Preview buy-in' })).toBeEnabled()
  await page.getByRole('button', { name: 'Preview buy-in' }).click()
  await expect(
    page.getByRole('dialog', { name: 'Preview synthetic buy-in?' }),
  ).toBeVisible()
  await page.getByRole('button', { name: 'Record preview' }).click()
  await expect(
    page.getByRole('alert').filter({ hasText: 'Accepted: 200000 whole points.' }),
  ).toBeVisible()

  await page.getByRole('tab', { name: 'Return' }).click()
  await page.getByRole('combobox', { name: 'Points per buy-in' }).click()
  await page.getByRole('option', { name: '200 points' }).click()
  await page.getByRole('radio', { name: 'Buy-in units' }).check()
  const returnUnits = page.getByRole('textbox', { name: 'Returned buy-in units' })
  await returnUnits.fill('1.185')
  await expect(page.getByRole('button', { name: 'Validate return' })).toBeEnabled()
  await page.getByRole('button', { name: 'Validate return' }).click()
  await expect(page.getByText('Accepted: 237 whole points are preserved exactly.')).toBeVisible()
  await returnUnits.fill('500000000.005')
  await expect(page.getByRole('button', { name: 'Validate return' })).toBeDisabled()
  await returnUnits.fill('0.3333')
  await expect(page.getByRole('button', { name: 'Validate return' })).toBeDisabled()

  await page.getByRole('radio', { name: 'Whole points' }).click()
  await expect(returnUnits).toHaveValue('0.3333')
  await expect(page.getByRole('radio', { name: 'Buy-in units' })).toBeChecked()
  await page.getByRole('button', { name: 'Discard unit draft and restore 100 points' }).click()
  await page.getByRole('combobox', { name: 'Points per buy-in' }).click()
  await page.getByRole('option', { name: '300 points' }).click()
  const points = page.getByRole('textbox', { name: 'Returned points' })
  await points.fill('100')
  await page.getByRole('radio', { name: 'Buy-in units' }).check()
  await expect(returnUnits).toHaveValue('0.3333')
  await expect(page.getByText(/derived from the exact 100 points/)).toBeVisible()
  await returnUnits.fill('0.3334')
  await expect(page.getByRole('button', { name: 'Validate return' })).toBeDisabled()
  await page.getByRole('radio', { name: 'Whole points' }).click()
  await expect(returnUnits).toHaveValue('0.3334')
  await expect(page.getByRole('radio', { name: 'Buy-in units' })).toBeChecked()
  await expect(page.getByText(/explicitly discard it before switching/)).toBeVisible()
  await page.getByRole('button', { name: 'Discard unit draft and restore 100 points' }).click()
  await expect(points).toHaveValue('100')

  await page.getByRole('radio', { name: 'Buy-in units' }).check()
  await returnUnits.fill('0.3333')
  await page.getByRole('radio', { name: 'Whole points' }).check()
  await expect(points).toHaveValue('100')
  await points.fill('600')
  await page.getByRole('radio', { name: 'Buy-in units' }).check()
  await expect(returnUnits).toHaveValue('2')
  await page.getByRole('radio', { name: 'Whole points' }).check()
  await expect(points).toHaveValue('600')
  await page.getByRole('radio', { name: 'Buy-in units' }).check()
  await returnUnits.fill('')
  await page.getByRole('radio', { name: 'Whole points' }).click()
  await expect(returnUnits).toHaveValue('')
  await expect(page.getByRole('radio', { name: 'Buy-in units' })).toBeChecked()
  await expect(page.getByText(/explicitly discard it before switching/)).toBeVisible()
  await page.getByRole('button', { name: 'Discard unit draft and restore 600 points' }).click()
  await expect(points).toHaveValue('600')
  await points.fill('0')
  await expect(page.getByRole('button', { name: 'Validate return' })).toBeEnabled()

  await page.getByRole('tab', { name: 'Expense' }).click()
  await page.getByRole('textbox', { name: 'Expense description' }).fill('Snacks')
  await page.getByRole('textbox', { name: 'Payer' }).fill('')
  await expect(page.getByText('A payer is required.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Preview expense' })).toBeDisabled()
  await page.getByRole('textbox', { name: 'Payer' }).fill('Alex')
  const expense = page.getByRole('textbox', { name: 'Expense amount' })
  await expense.fill('1000000.01')
  await expect(page.getByRole('button', { name: 'Preview expense' })).toBeDisabled()
  await expense.fill('1000000.00')
  await expect(page.getByRole('button', { name: 'Preview expense' })).toBeEnabled()

  await page.getByRole('tab', { name: 'Adjustment' }).click()
  await expect(page.getByRole('button', { name: 'Preview adjustment' })).toBeDisabled()
  await page.getByRole('combobox', { name: 'Player' }).click()
  await page.getByRole('option', { name: 'Jordan · −100 points' }).click()
  const adjustmentPoints = page.getByRole('textbox', { name: 'Adjustment points' })
  await adjustmentPoints.fill('6')
  await page.getByRole('textbox', { name: 'Reason' }).fill('Correct chip count')
  await expect(page.getByText(/remaining synthetic shortage is 5 points/)).toBeVisible()
  await expect(page.getByRole('button', { name: 'Preview adjustment' })).toBeDisabled()
  await adjustmentPoints.fill('5')
  await expect(page.getByRole('button', { name: 'Preview adjustment' })).toBeEnabled()
  await page.getByRole('button', { name: 'Preview adjustment' }).click()
  await expect(page.getByText('Synthetic balance: -100 → -95 points')).toBeVisible()
  await page.getByRole('button', { name: 'Confirm reviewed adjustment' }).click()
  await expect(page.getByText(/no ledger entry was written/)).toBeVisible()
  await page.getByRole('textbox', { name: 'Reason' }).fill('Changed after review')
  await expect(page.getByRole('button', { name: 'Confirm reviewed adjustment' })).not.toBeVisible()

  await page.getByRole('tab', { name: 'Settlement' }).click()
  const discrepancy = page.getByRole('textbox', { name: 'Outstanding chip discrepancy' })
  for (const value of ['', '0.', '5']) {
    await discrepancy.fill(value)
    await expect(page.getByRole('button', { name: 'Review settlement' })).toBeDisabled()
  }
  await discrepancy.fill('0')
  await expect(page.getByRole('button', { name: 'Review settlement' })).toBeEnabled()
  await page.getByRole('button', { name: 'Review settlement' }).click()
  await page.getByRole('button', { name: 'Confirm settlement' }).click()
  await expect(page.getByText('Synthetic settlement preview confirmed.')).toBeVisible()
  await discrepancy.fill('5')
  await expect(page.getByText('Enter a complete numeric zero to resolve the discrepancy.')).toBeVisible()
  await expect(page.getByText('Synthetic settlement preview confirmed.')).not.toBeVisible()
  await expect(page.getByRole('button', { name: 'Review settlement' })).toBeDisabled()

  const accessibility = await new AxeBuilder({ page }).analyze()
  expect(accessibility.violations).toEqual([])
})

for (const viewport of viewports) {
  test(`financial viewport: ${viewport.name}`, async ({ page }) => {
    await page.setViewportSize({
      width: viewport.width,
      height: viewport.height,
    })
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await page.goto('/financial-patterns')

    for (const tab of ['Buy-in', 'Return', 'Expense', 'Adjustment', 'Settlement']) {
      await page.getByRole('tab', { name: tab }).click()
      await expect(
        page.getByRole('heading', { name: 'Financial entry patterns' }),
      ).toBeVisible()
      expect(
        await page.evaluate(
          () => document.documentElement.scrollWidth <= window.innerWidth,
        ),
      ).toBe(true)

      const accessibility = await new AxeBuilder({ page }).analyze()
      expect(accessibility.violations).toEqual([])
    }
  })
}
