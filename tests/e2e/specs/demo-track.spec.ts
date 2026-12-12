import { expect, test, type BrowserContext, type Page } from '@playwright/test'
import { agentReplayActive, listAgentAudit, resetDemo, startAgentReplay } from '../support/api'
import { dropFixture, inbound850Row, priceVariancePo } from '../support/edi'
import { listConfirmedOrders } from '../support/mockerp'
import { signInAs, users } from '../support/session'
import { choose, placeOrder, sixPanelDoor, unitPriceLine } from '../support/storefront'

// The executable copy of the three-minute track in docs/DEMO_SCRIPT.md: one test per beat, in
// order, on one stack. The buyer window is the storefront tab; the ops window is the ops console.
test.describe.configure({ mode: 'serial' })

let buyerContext: BrowserContext
let opsContext: BrowserContext
let buyer: Page
let ops: Page

test.beforeAll(async ({ browser }, testInfo) => {
  await resetDemo()
  const baseURL = testInfo.project.use.baseURL
  buyerContext = await browser.newContext({ baseURL })
  opsContext = await browser.newContext({ baseURL })
  buyer = await buyerContext.newPage()
  ops = await opsContext.newPage()
  await signInAs(buyer, users.hometown)
  await signInAs(ops, users.ops)
})

test.afterAll(async () => {
  await buyerContext.close()
  await opsContext.close()
  await resetDemo()
})

test('beat 1: a door is configured and priced with its breakdown', async () => {
  await buyer
    .getByRole('navigation', { name: 'Main' })
    .getByRole('link', { name: 'Configure a door' })
    .click()
  await expect(buyer.getByRole('heading', { name: 'Sizes' })).toBeVisible()
  await choose(buyer, 'Glass', 'Half-lite')
  await choose(buyer, 'Hinges', 'Spring')
  await choose(buyer, 'Fire rating', '20 minute')

  await expect(buyer.getByRole('row', { name: /^Half-lite glass/ })).toContainText('95.00')
  await expect(buyer.getByRole('row', { name: /^Spring hinges/ })).toContainText('60.00')
  await expect(buyer.getByRole('row', { name: /^20-minute fire rating/ })).toContainText('150.00')
  await expect(buyer.getByRole('row', { name: /^Total/ })).toContainText('$939.00')
  await expect(buyer.getByRole('row', { name: /^FIRE-20-KIT/ })).toBeVisible()

  await buyer.getByRole('button', { name: 'Add to cart' }).click()
  await expect(buyer.getByText('Added to your cart.')).toBeVisible()
})

test('beat 2: the cart becomes an order confirmed by the ERP', async () => {
  await buyer.getByRole('link', { name: 'Go to cart' }).click()
  await expect(buyer.getByRole('heading', { name: 'Your cart' })).toBeVisible()
  await expect(buyer.getByText('36 x 80 steel, right-hand inswing')).toBeVisible()
  await placeOrder(buyer, 'PO-1001')

  await expect(buyer).toHaveURL(/\/orders\/W-000001$/)
  await expect(buyer.getByRole('heading', { name: 'Order W-000001' })).toBeVisible()
  await expect(buyer.getByText('Submitted', { exact: true }).first()).toBeVisible()
  await expect(buyer.getByText('ERP order CO000001').first()).toBeVisible()
  await expect(buyer.getByRole('cell', { name: 'ERP order CO000001 confirmed' })).toBeVisible()
  await expect(buyer.getByText('Total: $939.00')).toBeVisible()
  expect(await listConfirmedOrders()).toHaveLength(1)
})

test('beat 3: an ERP outage queues the order, recovery delivers it once, pre-fix mode duplicates it', async () => {
  await ops.goto('/ops')
  const chaos = ops.getByRole('form', { name: 'Chaos settings' })
  const erp = ops.getByRole('region', { name: /^ERP/ })
  const outbox = ops.getByRole('region', { name: 'Outbox' })

  // Latency first: the price page still answers, and says where the price came from.
  await chaos.getByLabel('Latency (ms)').fill('3000')
  await chaos.getByRole('button', { name: 'Apply' }).click()
  await expect(chaos.getByText('Chaos settings applied.')).toBeVisible()
  await buyer.goto(`/products/${sixPanelDoor}`)
  await expect(unitPriceLine(buyer)).toBeVisible({ timeout: 3_000 })
  await expect(buyer.getByText(/^Price as of /)).toBeVisible()

  // Then the outage.
  await chaos.getByLabel('Latency (ms)').fill('0')
  await chaos.getByLabel('ERP down').check()
  await chaos.getByRole('button', { name: 'Apply' }).click()
  await expect(chaos.getByText('Chaos settings applied.')).toBeVisible()
  await buyer.getByRole('button', { name: 'Add to cart' }).click()
  await expect(buyer.getByText('Added to your cart.')).toBeVisible()
  await buyer.getByRole('link', { name: 'Go to cart' }).click()
  await placeOrder(buyer, 'PO-4001')
  await expect(buyer).toHaveURL(/\/orders\/W-000002$/)
  await expect(buyer.getByText('Queued: waiting for the ERP')).toBeVisible()
  await expect(outbox.getByRole('link', { name: 'W-000002' })).toBeVisible()
  await expect(outbox.getByRole('cell', { name: 'Pending' })).toBeVisible()

  // Recovery: one ERP order for the web order.
  await chaos.getByLabel('ERP down').uncheck()
  await chaos.getByRole('button', { name: 'Apply' }).click()
  await expect(buyer.getByText('Submitted', { exact: true }).first()).toBeVisible({
    timeout: 20_000,
  })
  await expect(buyer.getByText('ERP order CO000002').first()).toBeVisible()
  await expect(erp.getByText('2 batches, 2 confirmed orders')).toBeVisible()
  await expect(erp.getByRole('row').filter({ hasText: 'W-000002' })).toHaveCount(1)

  // The RCA-001 reproduction: pre-fix mode plus a lost Confirm response.
  await ops.getByRole('checkbox', { name: /^Pre-fix mode/ }).click()
  await expect(ops.getByRole('checkbox', { name: /^Pre-fix mode/ })).toBeChecked()
  await chaos.getByLabel('Lose the next Confirm response').check()
  await chaos.getByRole('button', { name: 'Apply' }).click()
  await expect(chaos.getByText('Chaos settings applied.')).toBeVisible()
  await buyer.goto(`/products/${sixPanelDoor}`)
  await buyer.getByRole('button', { name: 'Add to cart' }).click()
  await expect(buyer.getByText('Added to your cart.')).toBeVisible()
  await buyer.getByRole('link', { name: 'Go to cart' }).click()
  await placeOrder(buyer, 'PO-4002')
  await expect(buyer).toHaveURL(/\/orders\/W-000003$/)
  await expect(buyer.getByText('NaiveRetry').first()).toBeVisible({ timeout: 20_000 })
  await expect(buyer.getByText('Submitted', { exact: true }).first()).toBeVisible({
    timeout: 20_000,
  })
  await expect(erp.getByText('4 batches, 4 confirmed orders')).toBeVisible()
  await expect(erp.getByRole('row').filter({ hasText: 'W-000003' })).toHaveCount(2)
})

test('beat 4: an EDI 850 with price variances becomes an order at contract prices', async () => {
  await dropFixture(ops, 'price-variance')
  const documents = ops.getByRole('table', { name: 'EDI documents' })
  const row = inbound850Row(documents, priceVariancePo)
  await expect(row.getByText('Ordered')).toBeVisible({ timeout: 30_000 })
  await expect(documents.getByRole('link', { name: /^Open 997 document/ })).toBeVisible()
  await expect(documents.getByRole('link', { name: /^Open 855 document/ })).toBeVisible()

  await row.getByRole('link', { name: /^Open 850 document/ }).click()
  await expect(ops.getByLabel('Raw document')).toContainText(priceVariancePo)
  const mapped = ops.getByRole('table', { name: 'Mapped lines' })
  await expect(mapped.getByText('price-changed (IP)').first()).toBeVisible()
  await expect(mapped.getByText('+$56.40')).toBeVisible()
  await expect(ops.getByRole('link', { name: /^outbound 997/ })).toBeVisible()
  await expect(ops.getByRole('link', { name: /^outbound 855/ })).toBeVisible()

  await ops.getByRole('link', { name: 'Order W-000004' }).click()
  await expect(ops.getByRole('heading', { name: 'Order W-000004' })).toBeVisible()
  await expect(ops.getByText('Total: $3,098.10')).toBeVisible()

  await ops.goto('/ops/edi')
  const report = ops.getByRole('table', { name: 'Variance report' })
  await expect(
    report.getByRole('row').filter({ hasText: priceVariancePo }).filter({ hasText: '+$56.40' }),
  ).toBeVisible()
  await expect(ops.getByText('+$146.30').first()).toBeVisible()
})

test('beat 5: the recorded agent run prepares a cart that a person has to submit', async () => {
  await resetDemo()
  await buyer.goto('/cart')
  await expect(buyer.getByRole('heading', { name: 'Your cart' })).toBeVisible()
  await expect(buyer.getByText('Your cart is empty.')).toBeVisible()

  await startAgentReplay('reorder-swap-double')
  await expect(buyer.getByText('Replay', { exact: true })).toBeVisible({ timeout: 15_000 })
  await expect.poll(agentReplayActive, { timeout: 60_000 }).toBe(false)
  await expect(buyer.getByText('Agent-prepared cart: review before submitting.')).toBeVisible({
    timeout: 15_000,
  })
  await expect(buyer.getByLabel('Quantity for Trim Board 1x4 Graphite')).toHaveValue('10')
  await expect(buyer.getByLabel('Quantity for Exterior Sealant Clear')).toHaveValue('12')
  await expect(buyer.getByLabel('Quantity for Door Casing 2in Pine')).toHaveValue('4')
  await expect(buyer.getByRole('button', { name: 'Place order' })).toBeVisible()

  await ops.goto('/ops')
  const audit = ops.getByRole('region', { name: 'Agent' }).getByRole('table', {
    name: 'Agent audit',
  })
  await expect(audit.getByRole('cell', { name: 'replay' }).first()).toBeVisible()
  await expect(audit.getByRole('row').filter({ hasText: 'set_cart_lines' })).toContainText('ok')
  expect((await listAgentAudit({ channel: 'replay' })).length).toBe(7)
  await expect(ops.getByRole('region', { name: 'Agent' }).getByText(/submit/i)).toHaveCount(0)
})
