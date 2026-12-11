import { expect, test } from '@playwright/test'
import { placeConfiguredOrder } from './support'

test('a configured door becomes a simulated order without leaving the origin', async ({
  page,
}, testInfo) => {
  const origin = new URL(testInfo.project.use.baseURL ?? '').origin
  const foreign: string[] = []
  page.on('request', (request) => {
    if (new URL(request.url()).origin !== origin) foreign.push(request.url())
  })

  await placeConfiguredOrder(page, 'PO-2001')

  await expect(page).toHaveURL(/#\/orders\/P-000001$/)
  await expect(page.getByRole('heading', { name: 'Order P-000001' })).toBeVisible()
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('Simulated').first()).toBeVisible()

  expect(foreign).toEqual([])
})
