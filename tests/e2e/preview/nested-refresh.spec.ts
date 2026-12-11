import { expect, test } from '@playwright/test'
import { placeConfiguredOrder } from './support'

test('a hard reload on the order URL renders the order', async ({ page }) => {
  await placeConfiguredOrder(page, 'PO-2001')
  await page.reload()
  await expect(page).toHaveURL(/#\/orders\/P-000001$/)
  await expect(page.getByRole('heading', { name: 'Order P-000001' })).toBeVisible()
})
