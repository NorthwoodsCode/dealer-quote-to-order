import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { addFromProductPage, placeOrder, sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('a placed order shows the timeline stepper with its summary beside the Timeline table', async ({
  page,
}) => {
  await signInAs(page, users.hometown)
  await addFromProductPage(page, sixPanelDoor, 1)
  await page.goto('/cart')
  await placeOrder(page, 'PO-4101')
  await expect(page).toHaveURL(/\/orders\/W-\d{6}$/)
  await expect(page.getByRole('heading', { name: /^Order W-\d{6}$/ })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Timeline' })).toBeVisible()

  const stepper = page.getByTestId('timeline-stepper')
  await expect(stepper).toBeVisible()
  expect(await stepper.locator('li').count()).toBeGreaterThan(0)
  const summary = page.getByTestId('timeline-stepper').locator('xpath=following-sibling::p')
  await expect(summary).not.toBeEmpty()
})

test('chaos presets turn the banner on, Clear chaos turns it off, and Reset asks first', async ({
  page,
}) => {
  await signInAs(page, users.ops)
  await page.goto('/ops')
  await expect(page.getByRole('heading', { name: 'Ops console' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Chaos: off' })).toBeVisible()

  await page.getByRole('button', { name: 'Preset: ERP slow' }).click()
  await expect(page.getByText('Chaos settings applied.')).toBeVisible()
  const banner = page.getByRole('status').filter({ hasText: 'Chaos on:' })
  await expect(banner).toContainText('Chaos on: 3000 ms latency')
  await expect(page.getByLabel('Latency (ms)')).toHaveValue('3000')
  await expect(page.getByRole('link', { name: 'Chaos: on' })).toBeVisible()

  await banner.getByRole('button', { name: 'Clear chaos' }).click()
  await expect(banner).toHaveCount(0)
  await expect(page.getByLabel('Latency (ms)')).toHaveValue('0')

  await page.getByRole('button', { name: 'Reset demo' }).click()
  const dialog = page.getByRole('dialog', { name: 'Reset the demo?' })
  await expect(dialog).toBeVisible()
  await page.keyboard.press('Escape')
  await expect(dialog).toBeHidden()

  await page.getByRole('button', { name: 'Reset demo' }).click()
  await expect(dialog).toBeVisible()
  await dialog.getByRole('button', { name: 'Yes, reset' }).click()
  await expect(dialog).toBeHidden()
  await expect(page.getByText(/^Reset in \d+ ms\.$/)).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Ops console' })).toBeVisible()
})
