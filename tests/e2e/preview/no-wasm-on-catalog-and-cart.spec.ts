import { expect, test } from '@playwright/test'
import { openRoute, signInAsHometown } from './support'

test('browsing the catalog signed out and opening the empty cart never load the WebAssembly runtime', async ({
  page,
}) => {
  const frameworkRequests: string[] = []
  page.on('request', (request) => {
    if (request.url().includes('/_framework/')) frameworkRequests.push(request.url())
  })

  await openRoute(page, '/products')
  await expect(page.getByRole('heading', { name: 'Products' })).toBeVisible()
  await expect(page.locator('a[href*="#/products/"]').first()).toBeVisible()
  await page.waitForLoadState('networkidle')

  await signInAsHometown(page)
  await openRoute(page, '/cart')
  await expect(page.getByRole('heading', { name: 'Your cart' })).toBeVisible()
  await expect(page.getByText('Your cart is empty.')).toBeVisible()
  await page.waitForLoadState('networkidle')

  expect(frameworkRequests).toEqual([])
})
