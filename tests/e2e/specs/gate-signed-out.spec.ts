import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { openConfigurator, sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('the catalog lists products and asks the visitor to sign in for prices', async ({ page }) => {
  await page.goto('/products')
  await expect(page.getByRole('heading', { level: 2 }).first()).toBeVisible()
  await expect(page.getByRole('link', { name: 'Sign in to see prices' }).first()).toBeVisible()
  await expect(page.getByText(/\$\d/)).toHaveCount(0)
})

test('a product page shows availability but no price and no cart button', async ({ page }) => {
  await page.goto(`/products/${sixPanelDoor}`)
  await expect(page.getByRole('heading', { name: 'Availability' })).toBeVisible()
  await expect(page.getByRole('table')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Sign in to see prices' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Price', exact: true })).toHaveCount(0)
  await expect(page.getByText(/\$\d/)).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Add to cart' })).toHaveCount(0)
})

test('the configurator shows sizes and parts but no price and a disabled cart button', async ({
  page,
}) => {
  await openConfigurator(page)
  await expect(page.getByRole('heading', { name: /^Price/ })).toHaveCount(0)
  await expect(page.getByText(/\$\d/)).toHaveCount(0)
  await expect(page.getByRole('button', { name: 'Add to cart' })).toBeDisabled()
  await expect(page.getByText('Sign in to add to cart.')).toBeVisible()
})
