import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { getOrderHead, listConfirmedOrders } from '../support/mockerp'
import { signInAs, users } from '../support/session'
import { openConfigurator, placeOrder } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('a configured door goes from the configurator to a confirmed ERP order', async ({ page }) => {
  await signInAs(page, users.hometown)
  await openConfigurator(page)
  await expect(page.getByRole('heading', { name: /^Price/ })).toBeVisible()

  const addToCart = page.getByRole('button', { name: 'Add to cart' })
  await expect(addToCart).toBeEnabled()
  await addToCart.click()
  await expect(page.getByText('Added to your cart.')).toBeVisible()

  await page.goto('/cart')
  await expect(page.getByText('36 x 80 steel, right-hand inswing')).toBeVisible()
  await placeOrder(page, 'PO-1001')

  await expect(page).toHaveURL(/\/orders\/W-000001$/)
  await expect(page.getByRole('heading', { name: 'Order W-000001' })).toBeVisible()
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('ERP order CO000001').first()).toBeVisible()
  await expect(page.getByRole('cell', { name: 'ERP order CO000001 confirmed' })).toBeVisible()

  const head = await getOrderHead('CO000001')
  expect(head.CUOR).toBe('W-000001')
  expect(head.CUNO).toBe('HOMETOWN')
  expect(head.YREF).toBe('PO-1001')

  const confirmed = await listConfirmedOrders()
  expect(confirmed).toHaveLength(1)
})
