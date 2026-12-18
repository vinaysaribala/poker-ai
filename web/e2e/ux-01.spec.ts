import { expect, test } from '@playwright/test'
import AxeBuilder from '@axe-core/playwright'
import type { TestInfo } from '@playwright/test'

const viewports = [
  { name: 'narrow', width: 320, height: 720 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1280, height: 800 },
]

test('synthetic design showcase is keyboard and narrow-screen usable', async ({
  page,
}) => {
  await page.goto('/')

  await expect(
    page.getByRole('heading', { name: 'Poker AI design system' }),
  ).toBeVisible()
  await expect(
    page.getByRole('table', { name: 'Synthetic player results' }),
  ).toBeVisible()

  const trigger = page.getByRole('button', { name: 'Open confirmation' })
  await trigger.focus()
  await page.keyboard.press('Enter')
  await expect(
    page.getByRole('dialog', { name: 'Confirm synthetic action' }),
  ).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(
    page.getByRole('dialog', { name: 'Confirm synthetic action' }),
  ).not.toBeVisible()

  await expect(page.getByRole('textbox', { name: 'Player name' })).toBeVisible()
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

    const trigger = page.getByRole('button', { name: 'Open confirmation' })
    await trigger.focus()
    await expect(trigger).toBeFocused()
    await page.keyboard.press('Enter')

    const dialog = page.getByRole('dialog', {
      name: 'Confirm synthetic action',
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
