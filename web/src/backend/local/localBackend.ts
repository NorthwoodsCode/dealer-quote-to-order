import type { Backend, BackendMethod, BackendResponse } from '../Backend'
import { addLine, getCart, removeLine, updateLine } from './cart'
import { getSchema, validate } from './configurator'
import { getProduct, listProducts } from './catalog'
import { listFixtures, listPartners, runPlayground } from './edi'
import { getInventory } from './inventory'
import { getOrder, listOrders, submitOrder } from './orders'
import { getPricing } from './pricing'
import { notFound, ProblemError } from './problems'
import { seed } from './seed'
import { createSession, deleteCurrent, getCurrent, getOptions } from './session'
import type { KeyValueStore, LocalContext } from './storage'
import type { EdiPlaygroundRequest } from '../../api/storefrontApi'
import type { PreviewRuntime } from '../../preview/wasm'

/** What the local backend is built from. */
export interface LocalBackendOptions {
  store: KeyValueStore
  /** Loads the rules runtime on first use. */
  loadRuntime: () => Promise<PreviewRuntime>
  /** Clock; defaults to the real one. */
  now?: () => Date
  /** Id source for carts and cart lines; defaults to `crypto.randomUUID`. */
  newId?: () => string
}

interface Call {
  ctx: LocalContext
  query: URLSearchParams
  match: string[]
  body: unknown
  headers: Record<string, string> | undefined
}

interface Route {
  method: BackendMethod
  pattern: RegExp
  handle: (call: Call) => BackendResponse | Promise<BackendResponse>
}

const segment = (value: string) => decodeURIComponent(value)

const routes: Route[] = [
  {
    method: 'GET',
    pattern: /^health$/,
    handle: ({ ctx }) => ({
      status: 200,
      body: {
        status: 'ok',
        service: 'preview',
        version: 'preview',
        database: 'ok',
        time: ctx.now().toISOString(),
      },
    }),
  },
  {
    method: 'GET',
    pattern: /^api\/v1\/settings$/,
    handle: () => ({ status: 200, body: seed.settings }),
  },
  { method: 'GET', pattern: /^api\/v1\/sessions\/options$/, handle: () => getOptions() },
  {
    method: 'POST',
    pattern: /^api\/v1\/sessions$/,
    handle: ({ ctx, body }) => createSession(ctx, body),
  },
  { method: 'GET', pattern: /^api\/v1\/sessions\/current$/, handle: ({ ctx }) => getCurrent(ctx) },
  {
    method: 'DELETE',
    pattern: /^api\/v1\/sessions\/current$/,
    handle: ({ ctx }) => deleteCurrent(ctx),
  },
  { method: 'GET', pattern: /^api\/v1\/products$/, handle: ({ query }) => listProducts(query) },
  {
    method: 'GET',
    pattern: /^api\/v1\/products\/([^/]+)$/,
    handle: ({ match }) => getProduct(segment(match[1])),
  },
  {
    method: 'POST',
    pattern: /^api\/v1\/realtimepricing$/,
    handle: ({ ctx, body }) => getPricing(ctx, body),
  },
  {
    method: 'POST',
    pattern: /^api\/v1\/realtimeinventory$/,
    handle: ({ ctx, body }) => getInventory(ctx, body),
  },
  {
    method: 'GET',
    pattern: /^api\/v1\/configurator\/([^/]+)\/schema$/,
    handle: ({ match }) => getSchema(segment(match[1])),
  },
  {
    method: 'POST',
    pattern: /^api\/v1\/configurator\/([^/]+)\/validate$/,
    handle: ({ ctx, match, body }) => validate(ctx, segment(match[1]), body),
  },
  { method: 'GET', pattern: /^api\/v1\/carts\/current$/, handle: ({ ctx }) => getCart(ctx) },
  {
    method: 'POST',
    pattern: /^api\/v1\/carts\/current\/cartlines$/,
    handle: ({ ctx, body }) => addLine(ctx, body),
  },
  {
    method: 'PATCH',
    pattern: /^api\/v1\/carts\/current\/cartlines\/([^/]+)$/,
    handle: ({ ctx, match, body }) => updateLine(ctx, segment(match[1]), body),
  },
  {
    method: 'DELETE',
    pattern: /^api\/v1\/carts\/current\/cartlines\/([^/]+)$/,
    handle: ({ ctx, match }) => removeLine(ctx, segment(match[1])),
  },
  {
    method: 'POST',
    pattern: /^api\/v1\/orders$/,
    handle: ({ ctx, body, headers }) => submitOrder(ctx, body, headers),
  },
  { method: 'GET', pattern: /^api\/v1\/orders$/, handle: ({ ctx }) => listOrders(ctx) },
  {
    method: 'GET',
    pattern: /^api\/v1\/orders\/([^/]+)$/,
    handle: ({ ctx, match }) => getOrder(ctx, segment(match[1])),
  },
  { method: 'GET', pattern: /^api\/v1\/edi\/partners$/, handle: () => listPartners() },
  { method: 'GET', pattern: /^api\/v1\/edi\/fixtures$/, handle: () => listFixtures() },
  {
    method: 'POST',
    pattern: /^api\/v1\/edi\/playground$/,
    handle: async ({ ctx, body }) => ({
      status: 200,
      body: await runPlayground(
        ctx.loadRuntime,
        body as Partial<EdiPlaygroundRequest> | undefined,
        ctx.now().toISOString(),
      ),
    }),
  },
]

/**
 * Builds the backend that answers the storefront contract from the browser: seed data, a
 * `localStorage` session, cart and orders, and the C# rules (through the injected runtime) for
 * configuration and prices.
 */
export function createLocalBackend(options: LocalBackendOptions): Backend {
  const ctx: LocalContext = {
    store: options.store,
    loadRuntime: options.loadRuntime,
    now: options.now ?? (() => new Date()),
    newId: options.newId ?? (() => crypto.randomUUID()),
  }
  return {
    async request(method, path, body, headers): Promise<BackendResponse> {
      const [pathname, queryText = ''] = path.replace(/^\/+/, '').split('?')
      const query = new URLSearchParams(queryText)
      try {
        for (const route of routes) {
          const match = route.method === method ? route.pattern.exec(pathname) : null
          if (match) return await route.handle({ ctx, query, match, body, headers })
        }
        throw notFound(`No route ${method} /${pathname}.`)
      } catch (cause) {
        if (cause instanceof ProblemError) return cause.response
        throw cause
      }
    },
  }
}
