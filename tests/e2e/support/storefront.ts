import { expect, type Locator, type Page } from '@playwright/test'

/** The six-panel steel door used by the product-page flows. */
export const sixPanelDoor = 'DR-ST-36-80-6P'

/** Picks a value of a configurator option rendered as a radio group (for example "Material", "Fiberglass"). */
export async function choose(page: Page, group: string, value: string): Promise<void> {
  await page
    .getByRole('radiogroup', { name: group, exact: true })
    .getByRole('radio', { name: value, exact: true })
    .check()
}

/** Opens /configure/entry-door and waits until the sizes table and the bill of materials are shown. */
export async function openConfigurator(page: Page): Promise<void> {
  await page.goto('/configure/entry-door')
  await expect(page.getByRole('heading', { name: 'Sizes' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Bill of materials' })).toBeVisible()
}

/** The unit price line on a product page ("$123.00 per EA"); waits for it to render. */
export function unitPriceLine(page: Page): Locator {
  return page.getByText(/^\$[\d,]+\.\d{2} per /)
}

/** Adds a product from its product page and waits for the confirmation. */
export async function addFromProductPage(
  page: Page,
  productId: string,
  qty: number,
): Promise<void> {
  await page.goto(`/products/${productId}`)
  await page.getByLabel('Quantity').fill(String(qty))
  await page.getByRole('button', { name: 'Add to cart' }).click()
  await expect(page.getByText('Added to your cart.')).toBeVisible()
}

/** Fills the checkout form on /cart and submits it. */
export async function placeOrder(page: Page, poNumber: string, jobName?: string): Promise<void> {
  await page.getByLabel('PO number').fill(poNumber)
  if (jobName !== undefined) await page.getByLabel('Job name').fill(jobName)
  await page.getByRole('button', { name: 'Place order' }).click()
}
