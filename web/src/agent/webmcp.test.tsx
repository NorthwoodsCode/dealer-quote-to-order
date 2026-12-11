import { waitFor } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { storefrontApi } from '../api/storefrontApi'
import { signedInRoutes } from '../test/fixtures'
import { json, renderApp, stubFetch, type Handler } from '../test/renderApp'
import {
  buildWebMcpTools,
  findModelContext,
  WEBMCP_TOOL_NAMES,
  type ModelContextTool,
} from './webmcp'

interface Registration {
  tool: ModelContextTool
  signal: AbortSignal | undefined
}

const documentWithContext = document as Document & { modelContext?: unknown }

function installFakeModelContext(): Registration[] {
  const registrations: Registration[] = []
  documentWithContext.modelContext = {
    registerTool: (tool: ModelContextTool, options?: { signal?: AbortSignal }) => {
      registrations.push({ tool, signal: options?.signal })
      return Promise.resolve(undefined)
    },
  }
  return registrations
}

afterEach(() => {
  delete documentWithContext.modelContext
})

function routes(state: { toolsEnabled: boolean; webMcp: boolean }, extra: Record<string, Handler>) {
  return {
    ...signedInRoutes,
    'GET /api/v1/settings': () =>
      json({
        realTimePricing: true,
        realTimeInventory: true,
        storefrontAccess: 'SignInRequiredToAddToCartOrSeePrices',
        enableWebMcpTools: state.webMcp,
        brand: 'Northwoods Demo Supply',
        demoBadge: 'Demo: fictional company and data',
      }),
    'GET /api/v1/agent/status': () =>
      json({
        toolsEnabled: state.toolsEnabled,
        webMcpEnabled: state.webMcp,
        replay: { active: false },
      }),
    ...extra,
  }
}

describe('WebMCP tool definitions', () => {
  it('carries the named annotations', () => {
    const tools = buildWebMcpTools({
      getContext: () => Promise.reject(new Error('unused')),
      searchProducts: () => Promise.reject(new Error('unused')),
      setCartLines: () => Promise.reject(new Error('unused')),
    })
    expect(tools.map((tool) => tool.name)).toEqual([...WEBMCP_TOOL_NAMES])
    expect(tools.map((tool) => tool.annotations)).toEqual([
      { readOnlyHint: true },
      { readOnlyHint: true, untrustedContentHint: true },
      { consequentialHint: true },
    ])
  })

  it('finds no model context in a browser without the origin trial', () => {
    expect(findModelContext()).toBeUndefined()
  })
})

describe('useWebMcpTools', () => {
  it('registers three tools with a signal, calls the Api from execute and unregisters on the kill switch', async () => {
    document.cookie = 'XSRF-TOKEN=tok-buyer'
    const state = { toolsEnabled: true, webMcp: true }
    let putBody: unknown
    let putChannel: string | null = null
    stubFetch(
      routes(state, {
        'PUT /api/v1/agent/cart/lines': async (request) => {
          putBody = await request.json()
          putChannel = request.headers.get('X-Agent-Channel')
          return json({
            id: 'cart-1',
            customerId: 'C-100',
            shipToId: 'S-1',
            currency: 'USD',
            updatedAt: '2026-12-01T12:00:00Z',
            agentPrepared: true,
            lines: [],
          })
        },
      }),
    )
    const registrations = installFakeModelContext()
    const { store } = renderApp('/no-such-page')

    await waitFor(() => expect(registrations).toHaveLength(3))
    expect(registrations.map((entry) => entry.tool.name)).toEqual([...WEBMCP_TOOL_NAMES])
    expect(registrations.every((entry) => entry.signal?.aborted === false)).toBe(true)

    const setLines = registrations[2].tool
    const result = await setLines.execute({
      changes: [{ action: 'add', productId: 'TRIM-PINE-1X4', uom: 'EA', qty: 3 }],
    })
    expect(putBody).toEqual({
      changes: [{ action: 'add', productId: 'TRIM-PINE-1X4', uom: 'EA', qty: 3 }],
    })
    expect(putChannel).toBe('webmcp')
    expect(result).toMatchObject({ agentPrepared: true })

    state.toolsEnabled = false
    void store.dispatch(storefrontApi.util.invalidateTags(['Agent']))
    await waitFor(() => expect(registrations.every((entry) => entry.signal?.aborted)).toBe(true))
  })

  it('turns a rejected call into an error with the problem text', async () => {
    document.cookie = 'XSRF-TOKEN=tok-buyer'
    stubFetch(
      routes(
        { toolsEnabled: true, webMcp: true },
        {
          'PUT /api/v1/agent/cart/lines': () =>
            json(
              { title: 'Validation failed', detail: 'Change 0: over the cap', status: 400 },
              400,
              'application/problem+json',
            ),
        },
      ),
    )
    const registrations = installFakeModelContext()
    renderApp('/no-such-page')
    await waitFor(() => expect(registrations).toHaveLength(3))
    await expect(
      registrations[2].tool.execute({
        changes: [{ action: 'add', productId: 'X', uom: 'EA', qty: 5000 }],
      }),
    ).rejects.toThrow('Validation failed: Change 0: over the cap')
  })

  it.each([
    ['the WebMCP flag is off', { toolsEnabled: true, webMcp: false }],
    ['the kill switch is off', { toolsEnabled: false, webMcp: true }],
  ])('registers nothing when %s', async (_name, state) => {
    const fetchMock = stubFetch(routes(state, {}))
    const registrations = installFakeModelContext()
    renderApp('/no-such-page')
    await waitFor(() =>
      expect(
        fetchMock.mock.calls.some(([input]) => String((input as Request).url).includes('status')),
      ).toBe(true),
    )
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(registrations).toHaveLength(0)
  })

  it('does nothing in a browser without document.modelContext', async () => {
    const fetchMock = stubFetch(routes({ toolsEnabled: true, webMcp: true }, {}))
    renderApp('/no-such-page')
    await waitFor(() =>
      expect(
        fetchMock.mock.calls.some(([input]) => String((input as Request).url).includes('status')),
      ).toBe(true),
    )
    expect(findModelContext()).toBeUndefined()
  })
})
