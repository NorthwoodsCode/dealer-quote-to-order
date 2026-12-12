import { expect, test, type Browser, type Locator, type Page } from '@playwright/test'
import { mkdirSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { agentReplayActive, resetDemo, startAgentReplay } from '../support/api'
import { dropFixture, inbound850Row, priceVariancePo } from '../support/edi'
import { signInAs, users } from '../support/session'
import { choose, openConfigurator } from '../support/storefront'

const outputDir = fileURLToPath(new URL('../../../docs/screenshots/', import.meta.url))
const viewport = { width: 1280, height: 800 }

test.beforeAll(() => {
  mkdirSync(outputDir, { recursive: true })
})

test.beforeEach(async () => {
  await resetDemo()
})

test.afterAll(async () => {
  await resetDemo()
})

/** Saves the visible viewport as docs/screenshots/<name>.png, or the part of it inside `clip`. */
async function shoot(
  page: Page,
  name: string,
  clip?: { x: number; y: number; width: number; height: number },
): Promise<void> {
  await page.screenshot({
    path: `${outputDir}${name}.png`,
    fullPage: false,
    ...(clip ? { clip } : {}),
  })
}

/** Scrolls an element to the top of the viewport so the shot starts at it. */
async function scrollToTop(locator: Locator): Promise<void> {
  await locator.evaluate((element) => element.scrollIntoView({ block: 'start' }))
}

/** A second signed-in browser window, as the demo uses for the ops console. */
async function opsPage(browser: Browser, baseURL: string | undefined): Promise<Page> {
  const context = await browser.newContext({ baseURL, viewport })
  const page = await context.newPage()
  await signInAs(page, users.ops)
  return page
}

test('captures the storefront, the order, the ops console and the EDI screens', async ({
  page,
  browser,
}, testInfo) => {
  await signInAs(page, users.hometown)
  await expect(page.getByRole('heading', { name: 'Api health' })).toBeVisible()
  await shoot(page, 'home')

  await page.goto('/products')
  await expect(page.getByRole('heading', { level: 2 }).first()).toBeVisible()
  await expect(page.getByText('Loading price…')).toHaveCount(0)
  await shoot(page, 'catalog')

  await openConfigurator(page)
  await choose(page, 'Glass', 'Half-lite')
  await choose(page, 'Hinges', 'Spring')
  await choose(page, 'Fire rating', '20 minute')
  const breakdown = page.getByRole('row', { name: /^20-minute fire rating/ })
  await expect(breakdown).toContainText('150.00')
  await expect(page.getByRole('row', { name: /^Total/ })).toContainText('$939.00')
  await scrollToTop(page.getByRole('heading', { name: /^Price/ }))
  await shoot(page, 'configurator')
  await page.emulateMedia({ colorScheme: 'dark' })
  await expect(page.locator('html[data-theme="dark"]')).toBeAttached()
  await shoot(page, 'configurator-dark')
  await page.emulateMedia({ colorScheme: 'light' })
  await expect(page.locator('html[data-theme="light"]')).toBeAttached()

  await page.getByRole('button', { name: 'Add to cart' }).click()
  await expect(page.getByText('Added to your cart.')).toBeVisible()
  await page.goto('/cart')
  await expect(page.getByText('36 x 80 steel, right-hand inswing')).toBeVisible()
  await page.getByLabel('PO number').fill('PO-1001')
  await scrollToTop(page.getByRole('heading', { name: 'Your cart' }))
  await shoot(page, 'cart-checkout')

  await page.getByRole('button', { name: 'Place order' }).click()
  await expect(page).toHaveURL(/\/orders\/W-000001$/)
  await expect(page.getByText('ERP order CO000001').first()).toBeVisible()
  await expect(page.getByRole('cell', { name: 'ERP order CO000001 confirmed' })).toBeVisible()
  await shoot(page, 'order-timeline')

  const ops = await opsPage(browser, testInfo.project.use.baseURL)
  await ops.goto('/ops')
  const log = ops.getByRole('region', { name: 'Integration log' })
  await expect(log.getByRole('cell', { name: /Confirm$/ })).toBeVisible()
  const outbox = ops.getByRole('region', { name: 'Outbox' })
  await expect(outbox.getByRole('cell', { name: 'Done' })).toBeVisible()
  await expect(ops.getByRole('form', { name: 'Chaos settings' })).toBeVisible()
  await ops.setViewportSize({ width: viewport.width, height: 1500 })
  await shoot(ops, 'ops-console')
  await ops.setViewportSize(viewport)

  await dropFixture(ops, 'price-variance')
  const documents = ops.getByRole('table', { name: 'EDI documents' })
  await expect(inbound850Row(documents, priceVariancePo).getByText('Ordered')).toBeVisible({
    timeout: 30_000,
  })
  await scrollToTop(ops.getByRole('heading', { name: 'Price variance report' }))
  await shoot(ops, 'edi-variance-report')

  await inbound850Row(documents, priceVariancePo)
    .getByRole('link', { name: /^Open 850 document/ })
    .click()
  const mapped = ops.getByRole('table', { name: 'Mapped lines' })
  await expect(mapped.getByText('+$56.40')).toBeVisible()
  await scrollToTop(ops.getByRole('heading', { name: 'Mapping' }))
  await shoot(ops, 'edi-document')

  await page.goto('/what-is-real')
  await expect(page.getByRole('heading', { name: 'What is real' })).toBeVisible()
  await shoot(page, 'what-is-real')
  await ops.context().close()
})

test('captures the agent-prepared cart and the audit log after a replay', async ({
  page,
  browser,
}, testInfo) => {
  await signInAs(page, users.hometown)
  await page.goto('/cart')
  await expect(page.getByRole('heading', { name: 'Your cart' })).toBeVisible()
  await startAgentReplay('reorder-swap-double')
  await expect(page.getByText('Replay', { exact: true })).toBeVisible({ timeout: 15_000 })
  await expect.poll(agentReplayActive, { timeout: 60_000 }).toBe(false)
  await expect(page.getByText('Agent-prepared cart: review before submitting.')).toBeVisible({
    timeout: 15_000,
  })
  await expect(page.getByText('Replay', { exact: true })).toHaveCount(0)
  await expect(page.getByText('Trim Board 1x4 Graphite')).toBeVisible()
  await scrollToTop(page.getByRole('heading', { name: 'Your cart' }))
  await shoot(page, 'agent-prepared-cart')

  const ops = await opsPage(browser, testInfo.project.use.baseURL)
  await ops.goto('/ops')
  const audit = ops.getByRole('table', { name: 'Agent audit' })
  await expect(audit.getByRole('cell', { name: 'replay' }).first()).toBeVisible()
  await expect(audit.getByRole('row')).toHaveCount(8)
  // The tokens table renders after its query answers; wait for it so the guard below measures it.
  await expect(ops.getByRole('button', { name: /^Copy token for / }).first()).toBeVisible()
  // A viewport tall enough for the whole page keeps every box in page coordinates; the clip then
  // starts at the Audit log heading, below the Dealer tokens table, so no token is in the picture.
  await ops.setViewportSize({ width: viewport.width, height: 4000 })
  const heading = ops.getByRole('heading', { name: 'Audit log' })
  const tokens = ops
    .getByRole('heading', { name: 'Dealer tokens' })
    .locator('xpath=following::table[1]')
  const tokensBox = await tokens.boundingBox()
  const top = await heading.boundingBox()
  const bottom = await audit.boundingBox()
  if (!tokensBox || !top || !bottom) throw new Error('the Agent section is not laid out')
  expect(top.y).toBeGreaterThan(tokensBox.y + tokensBox.height)
  await shoot(ops, 'agent-audit-log', {
    x: 0,
    y: top.y - 8,
    width: viewport.width,
    height: bottom.y + bottom.height - top.y + 16,
  })
  await ops.context().close()
})
