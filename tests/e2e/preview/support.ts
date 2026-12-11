import { expect, type Page } from '@playwright/test'

/** The banner text every preview page shows, verbatim. */
export const bannerText =
  'Preview: runs entirely in your browser. ERP, order queue and agent tools are simulated or absent. Full version: see README.'

/** Opens a hash route under the preview base path ("/cart", "/orders/P-000001"). */
export async function openRoute(page: Page, route: string): Promise<void> {
  await page.goto(`#${route}`)
}

/** Signs in as the Hometown buyer through the sign-in page and waits for the layout to show them. */
export async function signInAsHometown(page: Page): Promise<void> {
  await openRoute(page, '/sign-in')
  await page.getByRole('button', { name: /Hometown Buyer/ }).click()
  await expect(page.getByText('Signed in as Hometown Buyer')).toBeVisible()
}

/**
 * Signs in, configures the default entry door, adds it to the cart and places the order with the
 * given PO number. Returns after the order page heading is shown.
 */
export async function placeConfiguredOrder(page: Page, poNumber: string): Promise<void> {
  await signInAsHometown(page)
  await openRoute(page, '/configure/entry-door')
  await expect(page.getByRole('heading', { name: /^Price/ })).toBeVisible()
  const addToCart = page.getByRole('button', { name: 'Add to cart' })
  await expect(addToCart).toBeEnabled()
  await addToCart.click()
  await expect(page.getByText('Added to your cart.')).toBeVisible()
  await openRoute(page, '/cart')
  await page.getByLabel('PO number').fill(poNumber)
  await page.getByRole('button', { name: 'Place order' }).click()
  await expect(page).toHaveURL(/#\/orders\/P-000001$/)
  await expect(page.getByRole('heading', { name: 'Order P-000001' })).toBeVisible()
}
