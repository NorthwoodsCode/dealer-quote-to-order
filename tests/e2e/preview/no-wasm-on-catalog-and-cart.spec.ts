import { expect, test } from '@playwright/test'
import { openRoute, signInAsHometown } from './support'

test('the catalog, a product page and the cart never load the WebAssembly runtime', async ({
  page,
}) => {
  const frameworkRequests: string[] = []
  page.on('request', (request) => {
    if (request.url().includes('/_framework/')) frameworkRequests.push(request.url())
  })

  await signInAsHometown(page)
  await openRoute(page, '/products')
  const firstProduct = page.locator('a[href*="#/products/"]').first()
  await expect(firstProduct).toBeVisible()
  await firstProduct.click()
  await expect(page).toHaveURL(/#\/products\/.+/)
  await expect(page.getByLabel('Quantity')).toBeVisible()

  await openRoute(page, '/cart')
  await expect(page.getByRole('button', { name: 'Place order' })).toBeVisible()

  expect(frameworkRequests).toEqual([])
})
