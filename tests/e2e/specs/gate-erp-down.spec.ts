import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { listConfirmedOrders } from '../support/mockerp'
import { signInAs, users } from '../support/session'
import { addFromProductPage, placeOrder, sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('with the ERP down an order waits as Queued and is delivered once an operator brings the ERP back', async ({
  page,
  browser,
}, testInfo) => {
  const opsContext = await browser.newContext({ baseURL: testInfo.project.use.baseURL })
  const ops = await opsContext.newPage()
  await signInAs(ops, users.ops)
  await ops.goto('/ops')
  const chaos = ops.getByRole('form', { name: 'Chaos settings' })
  await chaos.getByLabel('ERP down').check()
  await chaos.getByRole('button', { name: 'Apply' }).click()
  await expect(chaos.getByText('Chaos settings applied.')).toBeVisible()

  await signInAs(page, users.hometown)
  await addFromProductPage(page, sixPanelDoor, 1)
  await page.goto('/cart')
  await placeOrder(page, 'PO-4001')
  await expect(page).toHaveURL(/\/orders\/W-000001$/)
  await expect(page.getByText('Queued: waiting for the ERP')).toBeVisible()

  const outbox = ops.getByRole('region', { name: 'Outbox' })
  await expect(outbox.getByRole('link', { name: 'W-000001' })).toBeVisible()
  await expect(outbox.getByRole('cell', { name: 'Done' })).toHaveCount(0)

  const applied = ops.waitForResponse(
    (response) =>
      response.request().method() === 'PUT' &&
      new URL(response.url()).pathname === '/api/v1/ops/chaos',
  )
  await chaos.getByLabel('ERP down').uncheck()
  await chaos.getByRole('button', { name: 'Apply' }).click()
  expect((await applied).ok()).toBe(true)

  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible({
    timeout: 20_000,
  })
  await expect(page.getByText('ERP order CO000001').first()).toBeVisible()
  await expect(outbox.getByRole('cell', { name: 'Done' })).toBeVisible()
  expect(await listConfirmedOrders()).toHaveLength(1)
  await opsContext.close()
})
