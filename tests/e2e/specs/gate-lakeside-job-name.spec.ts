import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, signOut, users } from '../support/session'
import { addFromProductPage, placeOrder, sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('Lakeside must give a job name and Hometown does not', async ({ page }) => {
  await signInAs(page, users.lakeside)
  await addFromProductPage(page, sixPanelDoor, 2)
  await page.goto('/cart')
  await placeOrder(page, 'PO-2001')

  await expect(page.getByLabel('Job name')).toHaveAttribute('aria-invalid', 'true')
  await expect(page).toHaveURL(/\/cart$/)

  await page.getByLabel('Job name').fill('Lakeshore Office Build')
  await page.getByRole('button', { name: 'Place order' }).click()
  await expect(page).toHaveURL(/\/orders\/W-\d{6}$/)
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Lakeshore Office Build')).toBeVisible()

  await signOut(page)
  await signInAs(page, users.hometown)
  await addFromProductPage(page, sixPanelDoor, 1)
  await page.goto('/cart')
  await placeOrder(page, 'PO-1002')
  await expect(page).toHaveURL(/\/orders\/W-\d{6}$/)
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible()
})
