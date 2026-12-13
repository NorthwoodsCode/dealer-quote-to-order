import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { addFromProductPage, sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('the catalog shows a result count and Clear filters resets the search', async ({ page }) => {
  await page.goto('/products')
  const count = page.getByRole('status').filter({ hasText: /^\d+ products?$/ })
  await expect(count).toBeVisible()
  const all = await count.innerText()
  await expect(page.getByRole('button', { name: 'Clear filters' })).toHaveCount(0)

  const search = page.getByRole('searchbox', { name: 'Search products' })
  await search.fill('Six-Panel')
  await expect(page.getByRole('button', { name: 'Clear filters' })).toBeVisible()
  await expect(count).not.toHaveText(all)

  await page.getByRole('button', { name: 'Clear filters' }).click()
  await expect(search).toHaveValue('')
  await expect(count).toHaveText(all)
  await expect(page.getByRole('button', { name: 'Clear filters' })).toHaveCount(0)
})

test('a nonsense search shows the empty state with a next action', async ({ page }) => {
  await page.goto('/products')
  await page.getByRole('searchbox', { name: 'Search products' }).fill('zzqxv')
  await expect(
    page.getByText('No products match. Clear filters or try another word.'),
  ).toBeVisible()
  await expect(page.getByText('0 products')).toBeVisible()
  await page.getByRole('button', { name: 'Clear filters' }).click()
  await expect(page.getByRole('link', { name: /View product|Configure/ }).first()).toBeVisible()
})

test('the cart blocks an empty PO number with an inline error and counts characters', async ({
  page,
}) => {
  await signInAs(page, users.hometown)
  await addFromProductPage(page, sixPanelDoor, 1)
  await page.goto('/cart')

  const po = page.getByLabel('PO number')
  await expect(page.getByText('0 of 20 characters')).toBeVisible()
  await page.getByRole('button', { name: 'Place order' }).click()
  await expect(page.locator('#poNumber-error')).toHaveText('Enter a PO number.')
  await expect(po).toHaveAttribute('aria-invalid', 'true')
  await expect(po).toHaveAttribute('aria-describedby', /poNumber-error/)
  await expect(page).toHaveURL(/\/cart$/)

  await po.fill('PO-4821')
  await expect(page.getByText('7 of 20 characters')).toBeVisible()
  await expect(page.locator('#poNumber-error')).toHaveCount(0)
  await expect(page.getByText('Some customers need a job name on every order.')).toBeVisible()
  await expect(page.getByRole('complementary', { name: 'Order summary' })).toBeVisible()
})

test('the home page shows the five-step order flow and the status row', async ({ page }) => {
  await page.goto('/')
  const flow = page.getByRole('list', { name: 'Order flow' })
  await expect(flow.getByRole('listitem')).toHaveText([
    'Configure',
    'Price',
    'Cart',
    'Order',
    'ERP (simulated)',
  ])
  await expect(page.getByRole('heading', { name: 'Api health', level: 2 })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Demo settings', level: 2 })).toBeVisible()
})
