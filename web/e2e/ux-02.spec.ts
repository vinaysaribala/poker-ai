import { expect, test } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import type { TestInfo } from '@playwright/test'

const viewports = [
  { name: 'narrow', width: 320, height: 720 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1280, height: 800 },
]

test('synthetic application prototype is keyboard and narrow-screen usable', async ({
  page,
}) => {
  await page.goto('/')

  await expect(
    page.getByRole('heading', { name: 'Poker AI' }),
  ).toBeVisible()
  await expect(
    page.getByRole('heading', { name: 'Friday Night' }),
  ).toBeVisible()

  await page.getByRole('link', { name: 'Open immediate game' }).click()
  await expect(
    page.getByRole('heading', { name: 'Friday Night · Immediate game' }),
  ).toBeVisible()

  const trigger = page.getByRole('button', { name: 'Review open game' })
  await trigger.focus()
  await page.keyboard.press('Enter')
  await expect(
    page.getByRole('dialog', { name: 'Open synthetic game?' }),
  ).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(
    page.getByRole('dialog', { name: 'Open synthetic game?' }),
  ).not.toBeVisible()

  await trigger.click()
  await page.getByRole('button', { name: 'Cancel' }).click()
  await expect(page.getByText('Opening cancelled')).toBeVisible()

  await trigger.click()
  await page.getByRole('button', { name: 'Confirm' }).click()
  await expect(page.getByText('Synthetic game opened')).toBeVisible()

  await expect(page.getByRole('textbox', { name: 'Participant name' })).toBeVisible()
  await page.getByRole('textbox', { name: 'Participant name' }).fill('Casey')
  await page.getByRole('button', { name: 'Add synthetic participant' }).click()
  await expect(page.getByRole('cell', { name: 'Casey' })).toBeVisible()
  await expect(
    page.getByRole('textbox', { name: 'Participant name' }),
  ).toHaveValue('')

  await page.getByRole('combobox', { name: 'Current group' }).click()
  await page.getByRole('option', { name: 'Family Table' }).click()
  await expect(
    page.getByRole('heading', { name: 'Family Table · Immediate game' }),
  ).toBeVisible()
  await expect(
    page.getByRole('textbox', { name: 'Participant name' }),
  ).toHaveValue('')
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= window.innerWidth,
    ),
  ).toBe(true)

  const accessibility = await new AxeBuilder({ page }).analyze()
  expect(accessibility.violations).toEqual([])
})

for (const viewport of viewports) {
  test(`viewport baseline: ${viewport.name}`, async ({ page }, testInfo: TestInfo) => {
    await page.setViewportSize({
      width: viewport.width,
      height: viewport.height,
    })
    await page.emulateMedia({ reducedMotion: 'reduce' })
    await page.goto('/')

    await page.goto('/games/immediate')
    const trigger = page.getByRole('button', { name: 'Review open game' })
    await trigger.focus()
    await expect(trigger).toBeFocused()
    await page.keyboard.press('Enter')

    const dialog = page.getByRole('dialog', {
      name: 'Open synthetic game?',
    })
    await expect(dialog).toBeVisible()

    const cancel = page.getByRole('button', { name: 'Cancel' })
    const confirm = page.getByRole('button', { name: 'Confirm' })
    await expect(cancel).toBeVisible()
    await page.waitForTimeout(50)
    await expect(cancel).toBeFocused()
    await page.keyboard.press('Tab')
    await expect(confirm).toBeFocused()
    await page.keyboard.press('Tab')
    await expect(cancel).toBeFocused()
    await page.keyboard.press('Shift+Tab')
    await expect(confirm).toBeFocused()

    const openAccessibility = await new AxeBuilder({ page }).analyze()
    expect(openAccessibility.violations).toEqual([])

    await page.keyboard.press('Escape')
    await expect(dialog).not.toBeVisible()
    await expect(trigger).toBeFocused()

    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= window.innerWidth,
      ),
    ).toBe(true)

    await page.screenshot({
      path: testInfo.outputPath(
        `${viewport.name}-${viewport.width}x${viewport.height}.png`,
      ),
      fullPage: true,
      animations: 'disabled',
    })
  })
}
