import { expect, test, type Page } from '@playwright/test'
import { bannerText, openRoute, placeConfiguredOrder } from './support'

async function expectNoLiveErpClaim(page: Page): Promise<void> {
  const text = await page.locator('body').innerText()
  expect(text).not.toMatch(/live ERP/i)
}

test('the banner and the Simulated labels are present and nothing claims a live ERP', async ({
  page,
}) => {
  await openRoute(page, '/')
  await expect(page.getByText(bannerText)).toBeVisible()
  await expect(page.getByText('Simulated').first()).toBeVisible()
  await expectNoLiveErpClaim(page)

  await openRoute(page, '/products')
  await expect(page.getByText(bannerText)).toBeVisible()
  await expectNoLiveErpClaim(page)

  await openRoute(page, '/sign-in')
  await expect(page.getByText('Simulated').first()).toBeVisible()
  await expectNoLiveErpClaim(page)

  await openRoute(page, '/cart')
  await expect(page.getByText('Simulated').first()).toBeVisible()
  await expectNoLiveErpClaim(page)

  await placeConfiguredOrder(page, 'PO-2001')
  await expect(page.getByText(bannerText)).toBeVisible()
  await expect(page.getByText('Simulated').first()).toBeVisible()
  await expectNoLiveErpClaim(page)
})
