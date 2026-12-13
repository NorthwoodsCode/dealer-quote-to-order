import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { choose, openConfigurator } from '../support/storefront'

test.beforeEach(async ({ page }) => {
  await resetDemo()
  await signInAs(page, users.hometown)
  await openConfigurator(page)
})

test('the door swings open and closed from its toggle', async ({ page }) => {
  const slab = page.getByTestId('preview-slab')
  const closedPoints = await slab.getAttribute('points')

  const open = page.getByRole('button', { name: 'Open door' })
  await expect(open).toHaveAttribute('aria-pressed', 'false')
  await open.click()
  const close = page.getByRole('button', { name: 'Close door' })
  await expect(close).toHaveAttribute('aria-pressed', 'true')
  await expect(slab).not.toHaveAttribute('points', closedPoints ?? '')

  await close.click()
  await expect(page.getByRole('button', { name: 'Open door' })).toHaveAttribute(
    'aria-pressed',
    'false',
  )
  await expect(slab).toHaveAttribute('points', closedPoints ?? '')
})

test('the sticky summary shows the same total as the price table', async ({ page }) => {
  const priceTotal = await page
    .getByRole('row', { name: /^Total/ })
    .getByRole('cell')
    .innerText()
  await expect(page.getByTestId('summary-total')).toHaveText(`Total ${priceTotal}`)
  await expect(page.getByRole('region', { name: 'Order summary' })).toContainText('Lead time')

  await choose(page, 'Glass', 'Half-lite')
  await expect(page.getByRole('row', { name: /^Half-lite glass/ })).toBeVisible()
  const updated = await page
    .getByRole('row', { name: /^Total/ })
    .getByRole('cell')
    .innerText()
  expect(updated).not.toBe(priceTotal)
  await expect(page.getByTestId('summary-total')).toHaveText(`Total ${updated}`)
})

test('a violation offers a Fix button that moves focus to the control', async ({ page }) => {
  await choose(page, 'Material', 'Fiberglass')
  await choose(page, 'Fire rating', '20 minute')

  const fix = page.getByRole('button', {
    name: 'Fix: A 20-minute fire rating requires a steel slab',
  })
  await fix.click()

  const focusedGroup = await page.evaluate(
    () => document.activeElement?.closest('fieldset')?.id ?? document.activeElement?.id,
  )
  expect(['option-fireRating', 'option-material']).toContain(focusedGroup)
  await expect(page.locator('input:focus')).toBeVisible()
})

test('the exploded view names the part of the focused bill of materials row', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 900 })
  await page.getByRole('button', { name: 'FRAME-4916' }).focus()
  await expect(page.getByText('Part: FRAME-4916')).toBeVisible()
  await expect(page.getByTestId('exploded-part-FRAME-4916')).toHaveAttribute('data-active', 'true')
})
