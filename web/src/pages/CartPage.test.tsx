import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { formatDate } from '../lib/format'
import { addDays, todayIso } from '../lib/needBy'
import { cartLine, cartWith, signedInRoutes } from '../test/fixtures'
import { json, renderApp, stubFetch } from '../test/renderApp'

const configuredLine = {
  id: '33333333-3333-4333-8333-333333333333',
  productId: 'ENTRY-DOOR-SYS',
  productName: 'Entry Door System',
  uom: 'EA',
  qty: 1,
  configuration: {
    model: 'entry-door',
    selections: { material: 'steel' },
    derived: { unitLabel: '36 x 80 steel, right-hand inswing' },
    adderTotal: 25,
    leadTimeDays: 10,
  },
}

describe('CartPage', () => {
  afterEach(() => {
    window.sessionStorage.clear()
  })

  it('dates the order by its slowest line and reads the need-by date the configurator stored', async () => {
    window.sessionStorage.setItem('northwoods-need-by', addDays(todayIso(), 5))
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine, configuredLine])),
    })
    renderApp('/cart')
    const delivery = within(await screen.findByRole('region', { name: 'Delivery' }))
    expect(
      delivery.getByText(
        `Earliest ship date ${formatDate(addDays(todayIso(), 10))}, set by the 10-day lead time of Entry Door System.`,
      ),
    ).toBeInTheDocument()
    expect(delivery.getByLabelText('Needed on site')).toHaveValue(addDays(todayIso(), 5))
    expect(delivery.getByText(/5 days after your need-by date\.$/)).toBeInTheDocument()
  })

  it('says every line ships from stock when nothing is configured', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/carts/current': () => json(cartWith([cartLine])) })
    renderApp('/cart')
    const delivery = within(await screen.findByRole('region', { name: 'Delivery' }))
    expect(delivery.getByText(/^Every line ships from stock/)).toBeInTheDocument()
  })

  it('shows an empty cart message', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/carts/current': () => json(cartWith([])) })
    renderApp('/cart')
    expect(await screen.findByText(/Your cart is empty/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Browse products' })).toHaveAttribute(
      'href',
      '/products',
    )
  })

  it('renders lines, configured details and the subtotal', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine, configuredLine])),
    })
    renderApp('/cart')
    expect(await screen.findByText('Pine trim 1x4')).toBeInTheDocument()
    expect(screen.getByText('Subtotal: $10.00')).toBeInTheDocument()
    expect(screen.getByText('36 x 80 steel, right-hand inswing')).toBeInTheDocument()
    expect(screen.getByText('Lead time 10 days')).toBeInTheDocument()
    expect(screen.getAllByText('price unavailable')).toHaveLength(2)
    expect(screen.getByText('Some customers need a job name on every order.')).toBeInTheDocument()
    expect(screen.getByRole('option', { name: 'Pine Ridge Yard' })).toBeInTheDocument()
  })

  it('says so above the table when any line has a stale price', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([{ ...cartLine, priceSource: 'stale' }])),
    })
    renderApp('/cart')
    expect(await screen.findByText(/Some prices are the last answer the ERP gave/)).toBeVisible()
  })

  it('does not warn when every price is live', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/carts/current': () => json(cartWith([cartLine])) })
    renderApp('/cart')
    expect(await screen.findByText('Pine trim 1x4')).toBeInTheDocument()
    expect(screen.queryByText(/Some prices are the last answer/)).not.toBeInTheDocument()
  })

  it('updates a quantity with PATCH and removes a line with DELETE', async () => {
    let patch: unknown
    let deleted = false
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      [`PATCH /api/v1/carts/current/cartlines/${cartLine.id}`]: async (request) => {
        patch = await request.json()
        return json({ ...cartLine, qty: 5 })
      },
      [`DELETE /api/v1/carts/current/cartlines/${cartLine.id}`]: () => {
        deleted = true
        return new Response(null, { status: 204 })
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    const qty = await screen.findByLabelText('Quantity for Pine trim 1x4')
    await user.clear(qty)
    await user.type(qty, '5')
    await user.click(screen.getByRole('button', { name: 'Update' }))
    await waitFor(() => expect(patch).toEqual({ qty: 5 }))
    await user.click(screen.getByRole('button', { name: 'Remove Pine trim 1x4' }))
    await waitFor(() => expect(deleted).toBe(true))
  })

  it('submits with an Idempotency-Key and goes to the order on 202', async () => {
    let body: unknown
    let key: string | null = null
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'POST /api/v1/orders': async (request) => {
        body = await request.json()
        key = request.headers.get('Idempotency-Key')
        return json({ webOrderNumber: 'W-000123', status: 'Submitted' }, 202)
      },
      'GET /api/v1/orders/W-000123': () => new Response('{}', { status: 500 }),
    })
    const { router } = renderApp('/cart')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('PO number'), 'PO-77')
    await user.type(screen.getByLabelText('Job name'), 'Lake house')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    await waitFor(() => expect(router.state.location.pathname).toBe('/orders/W-000123'))
    expect(body).toEqual({ poNumber: 'PO-77', jobName: 'Lake house', shipToId: 'S-1' })
    expect(key).toMatch(/^[0-9a-f-]{36}$/)
  })

  it('shows field errors from a 400 and sends a new key on the next attempt', async () => {
    const keys: (string | null)[] = []
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'POST /api/v1/orders': (request) => {
        keys.push(request.headers.get('Idempotency-Key'))
        return json(
          {
            title: 'One or more fields are invalid',
            status: 400,
            traceId: 't',
            errors: { jobName: ['This customer requires a job name.'] },
          },
          400,
          'application/problem+json',
        )
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('PO number'), 'PO-1')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    expect(await screen.findByText('This customer requires a job name.')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('One or more fields are invalid')
    expect(screen.getByLabelText('Job name')).toHaveAttribute('aria-invalid', 'true')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    await waitFor(() => expect(keys).toHaveLength(2))
    expect(keys[0]).not.toBe(keys[1])
  })

  it('blocks an empty PO number with an inline error and sends nothing', async () => {
    let posted = false
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'POST /api/v1/orders': () => {
        posted = true
        return json({ webOrderNumber: 'W-000124', status: 'Submitted' }, 202)
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    const po = await screen.findByLabelText('PO number')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    expect(await screen.findByText('Enter a PO number.')).toHaveAttribute('id', 'poNumber-error')
    expect(po).toHaveAttribute('aria-invalid', 'true')
    expect(po).toHaveAttribute('aria-describedby', expect.stringContaining('poNumber-error'))
    expect(po).toHaveFocus()
    await user.type(po, 'P')
    expect(screen.queryByText('Enter a PO number.')).not.toBeInTheDocument()
    expect(posted).toBe(false)
  })

  it('counts the characters typed into the PO number', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/carts/current': () => json(cartWith([cartLine])) })
    renderApp('/cart')
    const user = userEvent.setup()
    expect(await screen.findByText('0 of 20 characters')).toBeInTheDocument()
    await user.type(screen.getByLabelText('PO number'), 'PO-123')
    expect(screen.getByText('6 of 20 characters')).toHaveAttribute('id', 'poNumber-count')
  })

  it('puts a server PO number error next to its field', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'POST /api/v1/orders': () =>
        json(
          {
            title: 'One or more fields are invalid',
            status: 400,
            errors: { poNumber: ['PO number was already used.'] },
          },
          400,
          'application/problem+json',
        ),
    })
    renderApp('/cart')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('PO number'), 'PO-9')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    expect(await screen.findByText('PO number was already used.')).toHaveAttribute(
      'id',
      'poNumber-error',
    )
    expect(screen.getByLabelText('PO number')).toHaveAttribute('aria-invalid', 'true')
  })

  it('marks a stale line and reprices with a busy state and a status message', async () => {
    let reads = 0
    let release: () => void = () => undefined
    const gate = new Promise<void>((resolve) => {
      release = resolve
    })
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': async () => {
        reads += 1
        if (reads > 1) await gate
        return json(
          cartWith([
            {
              ...cartLine,
              priceSource: reads > 1 ? 'live' : 'stale',
            },
          ]),
        )
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    expect(await screen.findByText('Stale price')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Reprice now' }))
    expect(await screen.findByRole('button', { name: 'Repricing...' })).toHaveAttribute(
      'aria-disabled',
      'true',
    )
    release()
    expect(await screen.findByText('Prices checked with the ERP just now.')).toBeInTheDocument()
    expect(screen.queryByText('Stale price')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Reprice now' })).not.toBeInTheDocument()
  })

  it('says when a reprice did not reach the ERP and keeps the stale notice and button', async () => {
    let reads = 0
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => {
        reads += 1
        return reads > 1
          ? json({ title: 'ERP unavailable', status: 503, traceId: 'tt' }, 503)
          : json(cartWith([{ ...cartLine, priceSource: 'stale' }]))
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Reprice now' }))
    expect(
      await screen.findByText(/Some prices are the last answer.*did not reach the ERP\./),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Reprice now' })).toBeInTheDocument()
    expect(screen.queryByText('Prices checked with the ERP just now.')).not.toBeInTheDocument()
  })

  it('shows a line count in the order summary', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine, configuredLine])),
    })
    renderApp('/cart')
    expect(await screen.findByText('2 lines')).toBeInTheDocument()
    expect(screen.getByRole('complementary', { name: 'Order summary' })).toBeInTheDocument()
  })

  it('reuses the key when the network failed', async () => {
    const keys: (string | null)[] = []
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'POST /api/v1/orders': (request) => {
        keys.push(request.headers.get('Idempotency-Key'))
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/cart')
    const user = userEvent.setup()
    await user.type(await screen.findByLabelText('PO number'), 'PO-1')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    await waitFor(() => expect(keys).toHaveLength(1))
    await screen.findByRole('alert')
    await user.click(screen.getByRole('button', { name: 'Place order' }))
    await waitFor(() => expect(keys).toHaveLength(2))
    expect(keys[0]).toBe(keys[1])
  })
})

describe('CartPage agent lane', () => {
  it('shows the review banner on an agent-prepared cart and not on others', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine], { agentPrepared: true })),
    })
    renderApp('/cart')
    expect(
      await screen.findByText('Agent-prepared cart: review before submitting.'),
    ).toBeInTheDocument()
  })

  it('has no banner and no badge on a manual cart', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'GET /api/v1/agent/status': () =>
        json({ toolsEnabled: true, webMcpEnabled: false, replay: { active: false } }),
    })
    renderApp('/cart')
    expect(await screen.findByText('Pine trim 1x4')).toBeInTheDocument()
    expect(screen.queryByText(/Agent-prepared cart/)).not.toBeInTheDocument()
    expect(screen.queryByText('Replay')).not.toBeInTheDocument()
  })

  it('shows the Replay badge with its progress while a recorded run is active', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/carts/current': () => json(cartWith([cartLine])),
      'GET /api/v1/agent/status': () =>
        json({
          toolsEnabled: true,
          webMcpEnabled: false,
          replay: {
            active: true,
            taskId: 'reorder-swap-double',
            title: 'Reorder',
            step: 3,
            total: 8,
          },
        }),
    })
    renderApp('/cart')
    expect(await screen.findByText('Replay')).toBeInTheDocument()
    expect(screen.getByText('Reorder: step 3 of 8')).toBeInTheDocument()
  })
})
