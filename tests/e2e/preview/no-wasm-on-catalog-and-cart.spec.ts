import { expect, test } from '@playwright/test'
import { openRoute, signInAsHometown } from './support'

test('the catalog and the cart never load the WebAssembly runtime', async ({ page }) => {
  const frameworkRequests: string[] = []
  page.on('request', (request) => {
    if (request.url().includes('/_framework/')) frameworkRequests.push(request.url())
  })

  await signInAsHometown(page)
  await openRoute(page, '/products')
  await expect(page.getByRole('heading', { name: 'Products' })).toBeVisible()
  await expect(page.locator('a[href*="#/products/"]').first()).toBeVisible()

  await openRoute(page, '/cart')
  await expect(page.getByRole('button', { name: 'Place order' })).toBeVisible()

  expect(frameworkRequests).toEqual([])
})
