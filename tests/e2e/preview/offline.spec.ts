import { expect, test } from '@playwright/test'
import { openRoute } from './support'

test('the shell renders after a reload with the network off', async ({ page, context }) => {
  await openRoute(page, '/')
  await page.evaluate(async () => {
    await navigator.serviceWorker.ready
  })
  await page.waitForFunction(() => navigator.serviceWorker.controller !== null, undefined, {
    timeout: 30_000,
  })

  await context.setOffline(true)
  try {
    await page.reload()
    await expect(page.getByRole('link', { name: 'Northwoods Demo Supply' })).toBeVisible()
  } finally {
    await context.setOffline(false)
  }
})
