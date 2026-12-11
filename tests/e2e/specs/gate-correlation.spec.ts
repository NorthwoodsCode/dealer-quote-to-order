import { expect, test } from '@playwright/test'
import { listIntegrationLog, resetDemo } from '../support/api'
import { signInAs, signOut, users } from '../support/session'
import { addFromProductPage, placeOrder, sixPanelDoor } from '../support/storefront'

const traceparent = /^00-([0-9a-f]{32})-[0-9a-f]{16}-01$/

test.beforeEach(async () => {
  await resetDemo()
})

test('every ERP call of an order carries the trace id the browser sent, and the ops console finds them by it', async ({
  page,
}) => {
  await signInAs(page, users.hometown)
  await addFromProductPage(page, sixPanelDoor, 2)
  await page.goto('/cart')

  const submit = page.waitForRequest(
    (request) =>
      request.method() === 'POST' && new URL(request.url()).pathname === '/api/v1/orders',
  )
  await placeOrder(page, 'PO-3001')
  const header = (await (await submit).allHeaders())['traceparent'] ?? ''
  const match = traceparent.exec(header)
  expect(match, `traceparent header was "${header}"`).not.toBeNull()
  const traceId = (match as RegExpExecArray)[1]

  await expect(page).toHaveURL(/\/orders\/W-000001$/)
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible()
  await expect(page.locator(`code[title="${traceId}"]`).first()).toBeVisible()

  const rows = await listIntegrationLog({ traceId })
  const transactions = rows.map((row) => row.transaction)
  expect(transactions).toEqual(expect.arrayContaining(['AddBatchHead', 'AddBatchLine', 'Confirm']))
  expect(rows.map((row) => row.outcome)).toEqual(rows.map(() => 'ok'))
  const forOrder = await listIntegrationLog({ webOrderNumber: 'W-000001' })
  expect(forOrder.length).toBeGreaterThanOrEqual(3)
  expect(forOrder.map((row) => row.traceId)).toEqual(forOrder.map(() => traceId))

  await signOut(page)
  await signInAs(page, users.ops)
  await page.goto('/ops')
  await expect(page.getByRole('heading', { name: 'Ops console' })).toBeVisible()

  const log = page.getByRole('region', { name: 'Integration log' })
  await log.getByLabel('Trace id').fill(traceId)
  await expect(log.locator(`code[title="${traceId}"]`).first()).toBeVisible()
  await expect(log.locator('tbody tr')).toHaveCount(rows.length)
  const shownTraceIds = await log
    .locator('tbody code[title]')
    .evaluateAll((cells) => cells.map((cell) => cell.getAttribute('title')))
  expect(new Set(shownTraceIds)).toEqual(new Set([traceId]))

  const outbox = page.getByRole('region', { name: 'Outbox' })
  await expect(outbox.getByRole('link', { name: 'W-000001' })).toBeVisible()
  await expect(outbox.getByRole('cell', { name: 'Done' })).toBeVisible()
  await expect(outbox.getByRole('cell', { name: 'Confirmed' })).toBeVisible()
  await expect(
    page.getByRole('region', { name: /^ERP/ }).getByText('CO000001').first(),
  ).toBeVisible()
})
