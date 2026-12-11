import { expect, test, type Page } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, signOut, users } from '../support/session'
import { sixPanelDoor, unitPriceLine } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

async function readUnitPrice(page: Page): Promise<string> {
  await page.goto(`/products/${sixPanelDoor}`)
  await expect(unitPriceLine(page)).toBeVisible()
  await expect(page.getByText('ERP: simulated').first()).toBeVisible()
  return (await unitPriceLine(page).innerText()).trim()
}

test('two customers see different contract prices for the same product', async ({ page }) => {
  await signInAs(page, users.hometown)
  const hometownPrice = await readUnitPrice(page)

  await signOut(page)
  await signInAs(page, users.lakeside)
  const lakesidePrice = await readUnitPrice(page)

  expect(lakesidePrice).not.toBe(hometownPrice)
})
