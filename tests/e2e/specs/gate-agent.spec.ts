import { expect, test, type Page } from '@playwright/test'
import {
  agentReplayActive,
  agentRouteStatus,
  listAgentAudit,
  resetDemo,
  setAgentSettings,
  startAgentReplay,
} from '../support/api'
import { signInAs, users } from '../support/session'

/** What the injected fake model context records for each registered tool. */
interface Recorded {
  name: string
  annotations: Record<string, boolean>
  aborted: boolean
}

declare global {
  interface Window {
    __webmcp: {
      name: string
      annotations: Record<string, boolean>
      signal?: AbortSignal
      execute: (input: unknown) => Promise<unknown>
    }[]
  }
}

test.afterEach(async () => {
  // Leave the stack as the other specs expect it: both switches on, and a reset that also cancels a running replay.
  await setAgentSettings({ toolsEnabled: true, webMcpEnabled: true })
  await resetDemo()
})

test.beforeEach(async ({ page }) => {
  await resetDemo()
  // A browser without the WebMCP origin trial has no document.modelContext; this fake records what the page registers.
  await page.addInitScript(() => {
    window.__webmcp = []
    Object.defineProperty(document, 'modelContext', {
      configurable: true,
      value: {
        registerTool: (
          tool: {
            name: string
            annotations: Record<string, boolean>
            execute: (input: unknown) => Promise<unknown>
          },
          options?: { signal?: AbortSignal },
        ) => {
          window.__webmcp.push({
            name: tool.name,
            annotations: tool.annotations,
            signal: options?.signal,
            execute: tool.execute,
          })
          return Promise.resolve()
        },
      },
    })
  })
})

async function recorded(page: Page): Promise<Recorded[]> {
  return page.evaluate(() =>
    window.__webmcp.map((entry) => ({
      name: entry.name,
      annotations: entry.annotations,
      aborted: entry.signal?.aborted === true,
    })),
  )
}

test('an agent tool in the page prepares a cart that a person is asked to review', async ({
  page,
}) => {
  await setAgentSettings({ toolsEnabled: true, webMcpEnabled: true })
  await signInAs(page, users.hometown)

  await expect.poll(async () => (await recorded(page)).length, { timeout: 15_000 }).toBe(3)
  const tools = await recorded(page)
  expect(tools.map((tool) => tool.name)).toEqual([
    'northwoods_cart_context',
    'northwoods_search_products',
    'northwoods_set_cart_lines',
  ])
  expect(tools[0].annotations).toEqual({ readOnlyHint: true })
  expect(tools[1].annotations).toEqual({ readOnlyHint: true, untrustedContentHint: true })
  expect(tools[2].annotations).toEqual({ consequentialHint: true })

  await page.evaluate(() =>
    window.__webmcp
      .find((entry) => entry.name === 'northwoods_set_cart_lines')
      ?.execute({ changes: [{ action: 'add', productId: 'TRIMBD-1X4-GR', uom: 'EA', qty: 10 }] }),
  )
  await page.getByRole('link', { name: /^Cart/ }).click()
  await expect(page.getByText('Agent-prepared cart: review before submitting.')).toBeVisible()
  await expect(page.getByText('Trim Board 1x4 Graphite')).toBeVisible()
  await expect(page.getByLabel('Quantity for Trim Board 1x4 Graphite')).toHaveValue('10')
  expect((await listAgentAudit({ channel: 'webmcp' })).map((row) => row.tool)).toContain(
    'set_cart_lines',
  )
})

test('with the kill switch off the WebMCP tools are unregistered and the routes answer 503', async ({
  page,
}) => {
  await setAgentSettings({ toolsEnabled: true, webMcpEnabled: true })
  await signInAs(page, users.hometown)
  await expect.poll(async () => (await recorded(page)).length, { timeout: 15_000 }).toBe(3)

  await setAgentSettings({ toolsEnabled: false })
  await expect
    .poll(async () => (await recorded(page)).every((tool) => tool.aborted), { timeout: 10_000 })
    .toBe(true)
  expect(await agentRouteStatus('/api/v1/agent/context', 'HOMETOWN')).toBe(503)
})

test('a recorded run shows the Replay badge on the cart page and fills the audit log', async ({
  page,
}) => {
  await setAgentSettings({ toolsEnabled: true, webMcpEnabled: false })
  await signInAs(page, users.hometown)
  await page.goto('/cart')
  await expect(page.getByRole('heading', { name: 'Your cart' })).toBeVisible()

  await startAgentReplay('reorder-swap-double')
  await expect(page.getByText('Replay', { exact: true })).toBeVisible({ timeout: 15_000 })
  await expect.poll(agentReplayActive, { timeout: 60_000 }).toBe(false)
  await expect(page.getByText('Agent-prepared cart: review before submitting.')).toBeVisible({
    timeout: 15_000,
  })

  await signInAs(page, users.ops)
  await page.goto('/ops')
  const agent = page.getByRole('region', { name: 'Agent' })
  const audit = agent.getByRole('table', { name: 'Agent audit' })
  await expect(audit.getByRole('cell', { name: 'replay' }).first()).toBeVisible()
  expect((await listAgentAudit({ channel: 'replay' })).length).toBeGreaterThan(0)
})
