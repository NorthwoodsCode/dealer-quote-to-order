import { describe, expect, it, vi } from 'vitest'
import type { PreviewRuntime } from '../../preview/wasm'
import type { Backend, BackendResponse } from '../Backend'
import { createLocalBackend } from './localBackend'
import type { KeyValueStore } from './storage'

class FakeStore implements KeyValueStore {
  readonly data = new Map<string, string>()
  getItem(key: string) {
    return this.data.get(key) ?? null
  }
  setItem(key: string, value: string) {
    this.data.set(key, value)
  }
  removeItem(key: string) {
    this.data.delete(key)
  }
}

interface PriceLineInput {
  productId: string
  uom: string
  qty: number
}

/** A stand-in for the C# rules: 100.00 each, 90.00 from four, and one configuration rule. */
function fakeRuntime(): PreviewRuntime & { calls: string[] } {
  const calls: string[] = []
  return {
    calls,
    parseInterchange() {
      calls.push('parseInterchange')
      return '{}'
    },
    buildAcknowledgments(json) {
      calls.push('buildAcknowledgments')
      const input = JSON.parse(json) as { partnerId: string; content: string; asOf: string }
      return JSON.stringify({
        partnerId: input.partnerId,
        segments: [{ position: 1, id: 'ISA', elements: ['00'] }],
        envelope: { status: 'accepted', errors: [] },
        ack997: `997 for ${input.content} at ${input.asOf}`,
      })
    },
    priceLines(json) {
      calls.push('priceLines')
      const input = JSON.parse(json) as { asOf: string; lines: PriceLineInput[] }
      return JSON.stringify({
        results: input.lines.map((line) => {
          const unitPrice = line.qty >= 4 ? 90 : 100
          return {
            ...line,
            unitPrice,
            extendedPrice: unitPrice * line.qty,
            listPrice: 120,
            currency: 'USD',
            source: 'live',
            asOf: input.asOf,
            breaks: [{ minQty: 4, unitPrice: 90 }],
          }
        }),
      })
    },
    validateConfiguration(json) {
      calls.push('validateConfiguration')
      const input = JSON.parse(json) as {
        model: string
        selections: Record<string, string>
        customerId: string | null
        asOf: string
      }
      const violations =
        input.selections.fireRating === '20min' && input.selections.glass === 'fullLite'
          ? [{ ruleId: 'EX-FIRE-GLASS', message: 'No full-lite with fire rating.', optionIds: [] }]
          : []
      return JSON.stringify({
        model: input.model,
        valid: violations.length === 0,
        violations,
        derived: { unitLabel: '36 x 80' },
        bom: [],
        leadTimeDays: 12,
        ...(input.customerId && {
          price: {
            base: 689,
            adders: [{ ruleId: 'AD-MATERIAL', label: 'Fiberglass', amount: 50 }],
            contractAdjustment: -55,
            total: 684,
            currency: 'USD',
            source: 'live',
            asOf: input.asOf,
          },
        }),
      })
    },
  }
}

function setup(store: KeyValueStore = new FakeStore()) {
  const runtime = fakeRuntime()
  const loadRuntime = vi.fn(async () => runtime)
  let id = 0
  const backend = createLocalBackend({
    store,
    loadRuntime,
    now: () => new Date('2026-12-10T12:00:00Z'),
    // Guids, as the Api issues them; the cart-line routes reject anything else with a 400.
    newId: () => `00000000-0000-4000-8000-${String(++id).padStart(12, '0')}`,
  })
  return { backend, runtime, loadRuntime, store }
}

async function signIn(backend: Backend, email = 'buyer@hometown.demo') {
  const response = await backend.request('POST', 'api/v1/sessions', { email })
  expect(response.status).toBe(201)
}

const body = <T>(response: BackendResponse) => response.body as T

describe('settings, sessions and 401 problems', () => {
  it('serves the seed settings', async () => {
    const { backend } = setup()
    const response = await backend.request('GET', 'api/v1/settings')
    expect(body<{ brand: string }>(response).brand).toBe('Northwoods Demo Supply')
  })

  it('lists session options ordered by role then email, with customer names', async () => {
    const { backend } = setup()
    const options = body<{ email: string; customerName?: string }[]>(
      await backend.request('GET', 'api/v1/sessions/options'),
    )
    expect(options.map((o) => o.email)).toEqual([
      'buyer@hometown.demo',
      'buyer@lakeside.demo',
      'ops@northwoods.demo',
    ])
    expect(options[0].customerName).toBe('Hometown Lumber')
    expect(options[2].customerName).toBeUndefined()
  })

  it('answers 401 when signed out, then the session after sign-in and 401 again after sign-out', async () => {
    const { backend } = setup()
    const signedOut = await backend.request('GET', 'api/v1/sessions/current')
    expect(signedOut.status).toBe(401)
    expect(body<{ traceId: string; title: string }>(signedOut)).toMatchObject({
      title: 'Unauthorized',
      traceId: 'preview',
    })

    const created = await backend.request('POST', 'api/v1/sessions', {
      email: 'buyer@hometown.demo',
    })
    expect(created.status).toBe(201)
    expect(created.body).toMatchObject({
      user: { displayName: 'Hometown Buyer', role: 'buyer' },
      customer: { id: 'HOMETOWN' },
      shipTo: { id: 'HOMETOWN-YARD' },
    })
    expect((await backend.request('GET', 'api/v1/sessions/current')).status).toBe(200)

    expect((await backend.request('DELETE', 'api/v1/sessions/current')).status).toBe(204)
    expect((await backend.request('GET', 'api/v1/sessions/current')).status).toBe(401)
  })

  it('rejects empty, malformed and unknown emails', async () => {
    const { backend } = setup()
    expect((await backend.request('POST', 'api/v1/sessions', { email: ' ' })).status).toBe(400)
    expect((await backend.request('POST', 'api/v1/sessions', { email: 'nope' })).status).toBe(400)
    const unknown = await backend.request('POST', 'api/v1/sessions', { email: 'who@nowhere.demo' })
    expect(unknown.status).toBe(404)
    // The Api's wording, so a storefront message built from the problem reads the same in both modes.
    expect(unknown.body).toMatchObject({
      title: 'No seeded user has that email',
      detail:
        "'who@nowhere.demo' is not one of the demo users. Use GET /api/v1/sessions/options to list them.",
    })
  })

  it('keeps the session in storage so a new backend over the same store is still signed in', async () => {
    const store = new FakeStore()
    await signIn(setup(store).backend)
    expect((await setup(store).backend.request('GET', 'api/v1/sessions/current')).status).toBe(200)
  })

  it('answers 401 for cart, orders and pricing when signed out, but not for inventory', async () => {
    const { backend } = setup()
    expect((await backend.request('GET', 'api/v1/carts/current')).status).toBe(401)
    expect((await backend.request('GET', 'api/v1/orders')).status).toBe(401)
    expect(
      (
        await backend.request('POST', 'api/v1/realtimepricing', {
          lines: [{ productId: 'DR-ST-36-80-6P', uom: 'EA', qty: 1 }],
        })
      ).status,
    ).toBe(401)
    expect(
      (
        await backend.request('POST', 'api/v1/realtimeinventory', {
          productIds: ['DR-ST-36-80-6P'],
        })
      ).status,
    ).toBe(200)
  })

  it('answers 403 for an ops user on carts and pricing', async () => {
    const { backend } = setup()
    await signIn(backend, 'ops@northwoods.demo')
    expect((await backend.request('GET', 'api/v1/carts/current')).status).toBe(403)
    expect(
      (
        await backend.request('POST', 'api/v1/realtimepricing', {
          lines: [{ productId: 'DR-ST-36-80-6P', uom: 'EA', qty: 1 }],
        })
      ).status,
    ).toBe(403)
  })
})

describe('catalog', () => {
  type Page = {
    items: { id: string; name: string; category: string }[]
    page: number
    pageSize: number
    total: number
  }

  it('pages in name then id order with the Api page shape', async () => {
    const { backend } = setup()
    const all = body<Page>(await backend.request('GET', 'api/v1/products?pageSize=100'))
    const names = all.items.map((item) => item.name)
    expect(names).toEqual([...names].sort())
    expect(all.page).toBe(1)
    expect(all.pageSize).toBe(100)
    expect(all.total).toBe(all.items.length)

    const second = body<Page>(await backend.request('GET', 'api/v1/products?page=2&pageSize=5'))
    expect(second.items.map((item) => item.id)).toEqual(all.items.slice(5, 10).map((i) => i.id))
    expect(second.total).toBe(all.total)
  })

  it('searches id, name and description without regard to case, and filters by category', async () => {
    const { backend } = setup()
    const byId = body<Page>(await backend.request('GET', 'api/v1/products?q=dr-st-36'))
    expect(byId.items.length).toBeGreaterThan(0)
    expect(byId.items.every((item) => item.id.toLowerCase().includes('dr-st-36'))).toBe(true)

    const doors = body<Page>(await backend.request('GET', 'api/v1/products?category=entryDoors'))
    expect(doors.items.every((item) => item.category === 'entryDoors')).toBe(true)

    const none = body<Page>(await backend.request('GET', 'api/v1/products?q=zzzzqqqq'))
    expect(none).toMatchObject({ items: [], total: 0 })
  })

  it('validates paging, query length and category with a problem body', async () => {
    const { backend } = setup()
    const response = await backend.request('GET', 'api/v1/products?page=0&pageSize=101&category=x')
    expect(response.status).toBe(400)
    expect(Object.keys(body<{ errors: object }>(response).errors).sort()).toEqual([
      'category',
      'page',
      'pageSize',
    ])
    const long = await backend.request('GET', `api/v1/products?q=${'a'.repeat(101)}`)
    expect(long.status).toBe(400)
  })

  it('returns one product and 404 for an unknown one', async () => {
    const { backend } = setup()
    const found = await backend.request('GET', 'api/v1/products/DR-ST-36-80-6P')
    expect(found.body).toMatchObject({ id: 'DR-ST-36-80-6P', category: 'entryDoors' })
    const missing = await backend.request('GET', 'api/v1/products/NOPE')
    expect(missing.status).toBe(404)
    expect(missing.body).toMatchObject({ title: 'Not found', status: 404, traceId: 'preview' })
  })

  it('reports stock per warehouse and rejects unknown products', async () => {
    const { backend } = setup()
    const response = await backend.request('POST', 'api/v1/realtimeinventory', {
      productIds: ['DR-ST-32-80-6P'],
    })
    const result = body<{
      results: { warehouses: { warehouseId: string; available: number; uom: string }[] }[]
    }>(response).results[0]
    expect(result.warehouses.map((w) => [w.warehouseId, w.available, w.uom])).toEqual([
      ['WI1', 131, 'EA'],
      ['MN1', 0, 'EA'],
      ['PA1', 57, 'EA'],
    ])
    expect(
      (await backend.request('POST', 'api/v1/realtimeinventory', { productIds: ['NOPE'] })).status,
    ).toBe(400)
  })

  it('serves the entry-door schema and 404s other models', async () => {
    const { backend } = setup()
    const schema = await backend.request('GET', 'api/v1/configurator/entry-door/schema')
    expect(schema.body).toMatchObject({ model: 'entry-door', baseProductId: 'ENTRY-DOOR-SYS' })
    expect((await backend.request('GET', 'api/v1/configurator/window/schema')).status).toBe(404)
  })
})

describe('runtime loading', () => {
  it('does not load the runtime for catalog, session, inventory or cart reads', async () => {
    const { backend, loadRuntime } = setup()
    await signIn(backend)
    await backend.request('GET', 'api/v1/products')
    await backend.request('GET', 'api/v1/products/DR-ST-36-80-6P')
    await backend.request('GET', 'api/v1/configurator/entry-door/schema')
    await backend.request('POST', 'api/v1/realtimeinventory', { productIds: ['DR-ST-36-80-6P'] })
    await backend.request('GET', 'api/v1/carts/current')
    expect(loadRuntime).not.toHaveBeenCalled()
  })

  it('answers 503 when the runtime cannot be loaded', async () => {
    const backend = createLocalBackend({
      store: new FakeStore(),
      loadRuntime: () => Promise.reject(new Error('offline')),
    })
    await signIn(backend)
    const response = await backend.request('POST', 'api/v1/configurator/entry-door/validate', {
      selections: {},
    })
    expect(response.status).toBe(503)
    expect(response.body).toMatchObject({ title: 'Rules engine unavailable' })
  })

  it('maps a runtime error to a problem', async () => {
    const backend = createLocalBackend({
      store: new FakeStore(),
      loadRuntime: async () => ({
        validateConfiguration: () =>
          JSON.stringify({ error: { status: 400, field: 'selections.glass', message: 'bad' } }),
        priceLines: () => '{}',
        parseInterchange: () => '{}',
        buildAcknowledgments: () => '{}',
      }),
    })
    const response = await backend.request('POST', 'api/v1/configurator/entry-door/validate', {
      selections: {},
    })
    expect(response.status).toBe(400)
    expect(response.body).toMatchObject({ errors: { 'selections.glass': ['bad'] } })
  })
})

describe('pricing and configurator through the runtime', () => {
  it('prices lines for the signed-in customer and validates input like the Api', async () => {
    const { backend, loadRuntime } = setup()
    await signIn(backend)
    const response = await backend.request('POST', 'api/v1/realtimepricing', {
      lines: [{ productId: 'DR-ST-36-80-6P', uom: 'EA', qty: 5 }],
    })
    expect(response.status).toBe(200)
    expect(body<{ results: { unitPrice: number }[] }>(response).results[0].unitPrice).toBe(90)
    expect(loadRuntime).toHaveBeenCalledTimes(1)

    const bad = await backend.request('POST', 'api/v1/realtimepricing', {
      lines: [
        { productId: 'NOPE', uom: 'EA', qty: 1 },
        { productId: 'DR-ST-36-80-6P', uom: 'PK', qty: 0 },
      ],
    })
    expect(bad.status).toBe(400)
    expect(Object.keys(body<{ errors: object }>(bad).errors)).toEqual([
      'lines[0].productId',
      'lines[1].uom',
      'lines[1].qty',
    ])
  })

  it('validates a configuration, pricing it only for a signed-in buyer', async () => {
    const { backend } = setup()
    const anonymous = await backend.request('POST', 'api/v1/configurator/entry-door/validate', {
      selections: {},
    })
    expect(anonymous.body).toMatchObject({ valid: true })
    expect(body<{ price?: unknown }>(anonymous).price).toBeUndefined()

    await signIn(backend)
    const priced = await backend.request('POST', 'api/v1/configurator/entry-door/validate', {
      selections: {},
    })
    expect(body<{ price: { total: number } }>(priced).price.total).toBe(684)
    expect(
      (await backend.request('POST', 'api/v1/configurator/entry-door/validate', {})).status,
    ).toBe(400)
  })
})

describe('cart', () => {
  const line = { productId: 'DR-ST-36-80-6P', uom: 'EA' }

  it('adds a priced line and merges the same product and unit', async () => {
    const { backend } = setup()
    await signIn(backend)
    const first = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      ...line,
      qty: 2,
    })
    expect(first.status).toBe(201)
    expect(first.body).toMatchObject({
      qty: 2,
      unitPrice: 100,
      extendedPrice: 200,
      priceSource: 'live',
    })

    const merged = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      ...line,
      qty: 3,
    })
    expect(merged.body).toMatchObject({ id: body<{ id: string }>(first).id, qty: 5, unitPrice: 90 })

    const cart = body<{ lines: unknown[]; subtotal: number }>(
      await backend.request('GET', 'api/v1/carts/current'),
    )
    expect(cart.lines).toHaveLength(1)
    expect(cart.subtotal).toBe(450)
  })

  it('merges without asking the runtime again', async () => {
    const { backend, runtime } = setup()
    await signIn(backend)
    await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 1 })
    await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 1 })
    expect(runtime.calls).toEqual(['priceLines'])
  })

  it('caps one line at 9999', async () => {
    const { backend } = setup()
    await signIn(backend)
    await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 9999 })
    const over = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      ...line,
      qty: 1,
    })
    expect(over.status).toBe(400)
    expect(
      (await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 10000 }))
        .status,
    ).toBe(400)
  })

  it('changes quantity by the stored breaks without loading the runtime again', async () => {
    const { backend, runtime } = setup()
    await signIn(backend)
    const added = body<{ id: string }>(
      await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 1 }),
    )
    const patched = await backend.request('PATCH', `api/v1/carts/current/cartlines/${added.id}`, {
      qty: 4,
    })
    expect(patched.body).toMatchObject({ qty: 4, unitPrice: 90, extendedPrice: 360 })
    const back = await backend.request('PATCH', `api/v1/carts/current/cartlines/${added.id}`, {
      qty: 3,
    })
    expect(back.body).toMatchObject({ unitPrice: 100 })
    expect(runtime.calls).toEqual(['priceLines'])
    expect(
      (await backend.request('PATCH', `api/v1/carts/current/cartlines/${added.id}`, { qty: 0 }))
        .status,
    ).toBe(400)
    expect(
      (await backend.request('PATCH', 'api/v1/carts/current/cartlines/x', { qty: 2 })).status,
    ).toBe(400)
    expect(
      (
        await backend.request(
          'PATCH',
          'api/v1/carts/current/cartlines/11111111-2222-4333-8444-555555555555',
          { qty: 2 },
        )
      ).status,
    ).toBe(404)
  })

  it('deletes a line and 404s an unknown one', async () => {
    const { backend } = setup()
    await signIn(backend)
    const added = body<{ id: string }>(
      await backend.request('POST', 'api/v1/carts/current/cartlines', { ...line, qty: 1 }),
    )
    expect(
      (await backend.request('DELETE', `api/v1/carts/current/cartlines/${added.id}`)).status,
    ).toBe(204)
    expect(
      (await backend.request('DELETE', `api/v1/carts/current/cartlines/${added.id}`)).status,
    ).toBe(404)
    expect(
      body<{ lines: unknown[] }>(await backend.request('GET', 'api/v1/carts/current')).lines,
    ).toEqual([])
  })

  it('validates the request like the Api', async () => {
    const { backend } = setup()
    await signIn(backend)
    expect(
      (await backend.request('POST', 'api/v1/carts/current/cartlines', { uom: 'EA', qty: 1 }))
        .status,
    ).toBe(400)
    expect(
      (
        await backend.request('POST', 'api/v1/carts/current/cartlines', {
          productId: 'NOPE',
          uom: 'EA',
          qty: 1,
        })
      ).status,
    ).toBe(404)
    const bad = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      productId: 'DR-ST-36-80-6P',
      uom: 'PK',
      qty: 1.5,
    })
    expect(Object.keys(body<{ errors: object }>(bad).errors).sort()).toEqual(['qty', 'uom'])
    const configured = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      productId: 'DR-ST-36-80-6P',
      uom: 'EA',
      qty: 1,
      configuration: { model: 'entry-door', selections: {} },
    })
    expect(
      body<{ errors: { configuration: string[] } }>(configured).errors.configuration[0],
    ).toMatch(/not configurable/)
  })

  it('adds a configured line priced from the configuration and rejects violations', async () => {
    const { backend } = setup()
    await signIn(backend)
    const request = {
      productId: 'ENTRY-DOOR-SYS',
      uom: 'EA',
      qty: 2,
      configuration: { model: 'entry-door', selections: { material: 'fiberglass' } },
    }
    const added = await backend.request('POST', 'api/v1/carts/current/cartlines', request)
    expect(added.status).toBe(201)
    expect(added.body).toMatchObject({
      unitPrice: 684,
      extendedPrice: 1368,
      configuration: {
        model: 'entry-door',
        adderTotal: 50,
        leadTimeDays: 12,
        derived: { unitLabel: '36 x 80' },
      },
    })
    // Configured lines never merge.
    await backend.request('POST', 'api/v1/carts/current/cartlines', request)
    expect(
      body<{ lines: unknown[] }>(await backend.request('GET', 'api/v1/carts/current')).lines,
    ).toHaveLength(2)

    const violation = await backend.request('POST', 'api/v1/carts/current/cartlines', {
      ...request,
      configuration: {
        model: 'entry-door',
        selections: { fireRating: '20min', glass: 'fullLite' },
      },
    })
    expect(violation.status).toBe(400)
    expect(body<{ errors: { configuration: string[] } }>(violation).errors.configuration).toEqual([
      'No full-lite with fire rating.',
    ])
  })

  it('reprices a configured line through the rules when its quantity changes', async () => {
    const { backend, runtime } = setup()
    await signIn(backend)
    const added = body<{ id: string }>(
      await backend.request('POST', 'api/v1/carts/current/cartlines', {
        productId: 'ENTRY-DOOR-SYS',
        uom: 'EA',
        qty: 1,
        configuration: { model: 'entry-door', selections: { material: 'fiberglass' } },
      }),
    )
    const patched = await backend.request('PATCH', `api/v1/carts/current/cartlines/${added.id}`, {
      qty: 3,
    })
    expect(patched.status).toBe(200)
    expect(patched.body).toMatchObject({
      qty: 3,
      unitPrice: 684,
      extendedPrice: 2052,
      configuration: { adderTotal: 50 },
    })
    expect(runtime.calls).toEqual(['validateConfiguration', 'validateConfiguration'])
  })

  it('keeps the same cart id across reads before a line is added', async () => {
    const { backend } = setup()
    await signIn(backend)
    const first = body<{ id: string }>(await backend.request('GET', 'api/v1/carts/current'))
    const second = body<{ id: string }>(await backend.request('GET', 'api/v1/carts/current'))
    expect(second.id).toBe(first.id)
  })

  it('keeps one cart per customer and survives a reload of the backend', async () => {
    const store = new FakeStore()
    const first = setup(store).backend
    await signIn(first)
    await first.request('POST', 'api/v1/carts/current/cartlines', {
      productId: 'DR-ST-36-80-6P',
      uom: 'EA',
      qty: 1,
    })
    await signIn(first, 'buyer@lakeside.demo')
    expect(
      body<{ lines: unknown[] }>(await first.request('GET', 'api/v1/carts/current')).lines,
    ).toEqual([])
    await signIn(first)
    const reloaded = setup(store).backend
    expect(
      body<{ lines: unknown[] }>(await reloaded.request('GET', 'api/v1/carts/current')).lines,
    ).toHaveLength(1)
  })
})

describe('orders', () => {
  const key = (n: number) => ({ 'Idempotency-Key': `key-number-${n}` })

  async function cartWithOneLine(backend: Backend) {
    await backend.request('POST', 'api/v1/carts/current/cartlines', {
      productId: 'DR-ST-36-80-6P',
      uom: 'EA',
      qty: 2,
    })
  }

  it('numbers orders P-000001 upward, stores them, and empties the cart', async () => {
    const { backend } = setup()
    await signIn(backend)
    await cartWithOneLine(backend)
    const first = await backend.request(
      'POST',
      'api/v1/orders',
      { poNumber: ' PO-1 ', jobName: 'Lake house' },
      key(1),
    )
    expect(first.status).toBe(202)
    expect(first.body).toEqual({ webOrderNumber: 'P-000001', status: 'Submitted' })
    expect(
      body<{ lines: unknown[] }>(await backend.request('GET', 'api/v1/carts/current')).lines,
    ).toEqual([])

    await cartWithOneLine(backend)
    const second = await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-2' }, key(2))
    expect(body<{ webOrderNumber: string }>(second).webOrderNumber).toBe('P-000002')

    const list = body<{ webOrderNumber: string; poNumber: string; total: number }[]>(
      await backend.request('GET', 'api/v1/orders'),
    )
    expect(list.map((o) => o.webOrderNumber)).toEqual(['P-000002', 'P-000001'])
    expect(list[1]).toMatchObject({ poNumber: 'PO-1', total: 200, source: 'web' })
  })

  it('returns the order with one Simulated timeline event and no ERP number', async () => {
    const { backend } = setup()
    await signIn(backend)
    await cartWithOneLine(backend)
    await backend.request(
      'POST',
      'api/v1/orders',
      { poNumber: 'PO-1', notes: 'Call first' },
      key(1),
    )
    const detail = await backend.request('GET', 'api/v1/orders/P-000001')
    expect(detail.status).toBe(200)
    expect(detail.body).toMatchObject({
      webOrderNumber: 'P-000001',
      status: 'Submitted',
      notes: 'Call first',
      customer: { id: 'HOMETOWN', name: 'Hometown Lumber' },
      shipTo: { id: 'HOMETOWN-YARD' },
      total: 200,
      currency: 'USD',
      lines: [
        { lineNumber: 1, productId: 'DR-ST-36-80-6P', qty: 2, unitPrice: 100, extendedPrice: 200 },
      ],
      timeline: [
        {
          step: 'Simulated',
          message: 'Order kept in this browser; preview mode has no ERP',
        },
      ],
    })
    expect(body<{ erpOrderNumber?: string }>(detail).erpOrderNumber).toBeUndefined()
  })

  it('answers a repeated Idempotency-Key with the first order', async () => {
    const { backend } = setup()
    await signIn(backend)
    await cartWithOneLine(backend)
    await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-1' }, key(1))
    const again = await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-1' }, key(1))
    expect(again.body).toMatchObject({ webOrderNumber: 'P-000001' })
    expect(body<unknown[]>(await backend.request('GET', 'api/v1/orders'))).toHaveLength(1)
  })

  it('validates PO number, job name, notes, ship-to, key and empty cart', async () => {
    const { backend } = setup()
    await signIn(backend)
    const empty = await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-1' }, key(1))
    expect(empty.status).toBe(400)
    expect(body<{ errors: object }>(empty).errors).toEqual({ cart: ['The cart is empty.'] })

    await cartWithOneLine(backend)
    const bad = await backend.request(
      'POST',
      'api/v1/orders',
      {
        poNumber: 'P'.repeat(21),
        jobName: 'J'.repeat(31),
        notes: 'N'.repeat(501),
        shipToId: 'LAKESIDE-MAIN',
      },
      key(2),
    )
    expect(Object.keys(body<{ errors: object }>(bad).errors).sort()).toEqual([
      'jobName',
      'notes',
      'poNumber',
      'shipToId',
    ])
    const missing = await backend.request('POST', 'api/v1/orders', { poNumber: '  ' }, key(3))
    expect(body<{ errors: object }>(missing).errors).toEqual({
      poNumber: ['poNumber is required.'],
    })
    const noKey = await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-1' })
    expect(Object.keys(body<{ errors: object }>(noKey).errors)).toEqual(['Idempotency-Key'])
    // Nothing was stored by the failures.
    expect(body<unknown[]>(await backend.request('GET', 'api/v1/orders'))).toEqual([])
  })

  it('answers 404 for unknown or malformed order numbers and 403 for another customer', async () => {
    const { backend } = setup()
    await signIn(backend)
    await cartWithOneLine(backend)
    await backend.request('POST', 'api/v1/orders', { poNumber: 'PO-1' }, key(1))
    expect((await backend.request('GET', 'api/v1/orders/P-000099')).status).toBe(404)
    expect((await backend.request('GET', 'api/v1/orders/W-000001')).status).toBe(404)

    await signIn(backend, 'buyer@lakeside.demo')
    expect((await backend.request('GET', 'api/v1/orders/P-000001')).status).toBe(403)
    expect(body<unknown[]>(await backend.request('GET', 'api/v1/orders'))).toEqual([])

    await signIn(backend, 'ops@northwoods.demo')
    expect(body<unknown[]>(await backend.request('GET', 'api/v1/orders'))).toHaveLength(1)
    expect((await backend.request('GET', 'api/v1/orders/P-000001')).status).toBe(200)
    expect((await backend.request('POST', 'api/v1/orders', { poNumber: 'x' }, key(9))).status).toBe(
      403,
    )
  })

  it('continues the numbering after a reload', async () => {
    const store = new FakeStore()
    const first = setup(store).backend
    await signIn(first)
    await cartWithOneLine(first)
    await first.request('POST', 'api/v1/orders', { poNumber: 'PO-1' }, key(1))

    const reloaded = setup(store).backend
    await cartWithOneLine(reloaded)
    const second = await reloaded.request('POST', 'api/v1/orders', { poNumber: 'PO-2' }, key(2))
    expect(body<{ webOrderNumber: string }>(second).webOrderNumber).toBe('P-000002')
    expect(store.getItem('ndsp.sequence')).toBe('2')
  })
})

describe('routing', () => {
  it('answers health and 404 for unknown routes', async () => {
    const { backend } = setup()
    expect((await backend.request('GET', 'health')).body).toMatchObject({ status: 'ok' })
    expect((await backend.request('GET', 'api/v1/nothing')).status).toBe(404)
    expect((await backend.request('DELETE', 'api/v1/products')).status).toBe(404)
  })
})

describe('EDI routes', () => {
  it('lists the bundled partner profiles without loading the runtime', async () => {
    const { backend, loadRuntime } = setup()
    const response = await backend.request('GET', 'api/v1/edi/partners')
    expect(response.status).toBe(200)
    expect(body<unknown[]>(response)).toContainEqual({
      id: 'BIGBOX',
      name: 'BigBox Home Centers',
      customerId: 'BIGBOX',
      version: '004010',
      interchangeQualifier: 'ZZ',
      interchangeId: 'BIGBOXDEMO',
      priceTolerancePercent: 2,
      priceVarianceAction: 'accept-at-contract',
      gs1CompanyPrefix: expect.stringMatching(/^[0-9]+$/),
    })
    expect(loadRuntime).not.toHaveBeenCalled()
  })

  it('lists the seven sample 850s with their text', async () => {
    const { backend } = setup()
    const fixtures = body<{ name: string; partnerId: string; scenario: string; content: string }[]>(
      await backend.request('GET', 'api/v1/edi/fixtures'),
    )
    expect(fixtures.map((fixture) => fixture.name)).toEqual([
      'clean',
      'unknown-item',
      'uom-mismatch',
      'price-variance',
      'duplicate-po',
      'malformed-envelope',
      'non-default-delimiters',
    ])
    for (const fixture of fixtures) {
      expect(fixture.partnerId).toBe('BIGBOX')
      expect(fixture.scenario).toBe(fixture.name)
      expect(fixture.content.startsWith('ISA')).toBe(true)
    }
  })

  it('runs the playground through the runtime with the profile, the items and the clock', async () => {
    const buildAcknowledgments = vi.fn((json: string) => {
      const input = JSON.parse(json) as { partnerId: string }
      return JSON.stringify({ partnerId: input.partnerId, segments: [], envelope: {} })
    })
    const backend = createLocalBackend({
      store: new FakeStore(),
      loadRuntime: async () => ({ ...fakeRuntime(), buildAcknowledgments }),
      now: () => new Date('2026-12-10T09:30:00Z'),
    })
    const response = await backend.request('POST', 'api/v1/edi/playground', {
      partnerId: 'BIGBOX',
      content: 'ISA*00*',
    })
    expect(response.status).toBe(200)
    expect(body<{ partnerId: string }>(response).partnerId).toBe('BIGBOX')
    const input = JSON.parse((buildAcknowledgments.mock.calls[0] as unknown as string[])[0]) as {
      partnerId: string
      content: string
      profile: string
      items: string
      asOf: string
    }
    expect(input.asOf).toBe('2026-12-10T09:30:00.000Z')
    expect(input.content).toBe('ISA*00*')
    expect(JSON.parse(input.profile).id).toBe('BIGBOX')
    expect(input.items.split('\n')[0]).toBe('buyerPartNumber,productId,description')
  })

  it('answers 400 for a missing or oversized field and 404 for an unknown partner', async () => {
    const { backend, runtime } = setup()
    const missing = await backend.request('POST', 'api/v1/edi/playground', {})
    expect(missing.status).toBe(400)
    expect(body<{ errors: Record<string, string[]> }>(missing).errors).toHaveProperty('partnerId')
    expect(body<{ errors: Record<string, string[]> }>(missing).errors).toHaveProperty('content')

    const tooLong = await backend.request('POST', 'api/v1/edi/playground', {
      partnerId: 'BIGBOX',
      content: 'x'.repeat(65537),
    })
    expect(tooLong.status).toBe(400)

    const unknown = await backend.request('POST', 'api/v1/edi/playground', {
      partnerId: 'NOBODY',
      content: 'ISA',
    })
    expect(unknown.status).toBe(404)
    expect(runtime.calls).not.toContain('buildAcknowledgments')
  })

  it('maps a runtime error from the rules to a problem and a failing runtime to 503', async () => {
    const rejecting = createLocalBackend({
      store: new FakeStore(),
      loadRuntime: async () => ({
        ...fakeRuntime(),
        buildAcknowledgments: () =>
          JSON.stringify({ error: { status: 400, field: 'content', message: 'unreadable' } }),
      }),
    })
    const bad = await rejecting.request('POST', 'api/v1/edi/playground', {
      partnerId: 'BIGBOX',
      content: 'ISA',
    })
    expect(bad.status).toBe(400)
    expect(bad.body).toMatchObject({ errors: { content: ['unreadable'] } })

    const broken = createLocalBackend({
      store: new FakeStore(),
      loadRuntime: async () => {
        throw new Error('no wasm')
      },
    })
    const down = await broken.request('POST', 'api/v1/edi/playground', {
      partnerId: 'BIGBOX',
      content: 'ISA',
    })
    expect(down.status).toBe(503)
  })
})
