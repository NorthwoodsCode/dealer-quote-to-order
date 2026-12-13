import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { OpsPage } from './OpsPage'
import { signedInRoutes } from '../test/fixtures'
import { json, renderApp, signedOut, stubFetch, type Handler } from '../test/renderApp'

const TRACE = 'a1b2c3d4e5f60718293a4b5c6d7e8f90'

const opsSession = {
  user: { email: 'ops@example.test', displayName: 'Northwoods Ops', role: 'ops' },
}

const logRow = {
  id: 7,
  at: '2026-12-01T12:00:00Z',
  direction: 'api-to-erp',
  program: 'OIS100MI',
  transaction: 'Confirm',
  path: '/m3api-rest/execute/OIS100MI/Confirm',
  statusCode: 504,
  outcome: 'unavailable',
  durationMs: 12,
  traceId: TRACE,
  webOrderNumber: 'W-000123',
}

const errorRow = { ...logRow, id: 6, outcome: 'error', errorCode: 'XX001', statusCode: 200 }

function outboxEntry(extra: object = {}) {
  return {
    id: 3,
    webOrderNumber: 'W-000123',
    customerId: 'C-100',
    orderStatus: 'DeadLettered',
    status: 'Failed',
    step: 'HeadCreated',
    attempts: 3,
    maxAttempts: 3,
    createdAt: '2026-12-01T12:00:00Z',
    lastError: 'ERP unavailable',
    erpBatchNumber: 'B0001',
    ...extra,
  }
}

function opsRoutes(extra: Record<string, Handler> = {}): Record<string, Handler> {
  return {
    'GET /api/v1/sessions/current': () => json(opsSession),
    'GET /api/v1/ops/integration-log': () => json([logRow, errorRow]),
    'GET /api/v1/ops/outbox': () => json([outboxEntry()]),
    'GET /api/v1/ops/erp-orders': () =>
      json({
        batches: [{ orno: 'B0001' }, { orno: 'B0002' }],
        orders: [{ orno: 'CO000001', batchOrno: 'B0002', cuno: 'HOMETOWN', cuor: 'W-000122' }],
      }),
    'GET /api/v1/ops/chaos': () =>
      json({ latencyMs: 0, errorRate: 0, down: false, timeoutAfterCommit: false }),
    'GET /api/v1/ops/demo-mode': () => json({ naiveRetry: false }),
    'GET /api/v1/ops/agent/settings': () =>
      json({ toolsEnabled: true, webMcpEnabled: true, caps: {} }),
    ...extra,
  }
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('OpsPage', () => {
  it('shows every section to the ops user, with trace ids truncated and order links', async () => {
    stubFetch(opsRoutes())
    renderApp('/ops')
    for (const name of [
      'Integration log',
      'Outbox',
      'ERP ERP: simulated',
      'Chaos controls',
      'Pre-fix mode',
      'Reset demo',
    ]) {
      expect(await screen.findByRole('heading', { name })).toBeInTheDocument()
    }
    const log = screen.getByRole('region', { name: 'Integration log' })
    const trace = (await within(log).findAllByText(TRACE.slice(0, 8)))[0]
    expect(trace).toHaveAttribute('title', TRACE)
    expect(trace.tagName).toBe('CODE')
    expect(within(log).getByText('error (XX001)')).toBeInTheDocument()
    expect(within(log).getAllByRole('link', { name: 'W-000123' })[0]).toHaveAttribute(
      'href',
      '/orders/W-000123',
    )
    const erp = screen.getByRole('region', { name: /^ERP/ })
    expect(await within(erp).findByText('2 batches, 1 confirmed orders')).toBeInTheDocument()
    expect(within(erp).getByText('CO000001')).toBeInTheDocument()
  })

  it('links to the EDI documents', async () => {
    stubFetch(opsRoutes())
    renderApp('/ops')
    expect(
      await screen.findByRole('link', {
        name: 'EDI documents, inbox drop and price variance report',
      }),
    ).toHaveAttribute('href', '/ops/edi')
  })

  it('ships a confirmed order, shows the outcome and then hides the button', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let shipped: string | undefined
    stubFetch(
      opsRoutes({
        'POST /api/v1/ops/erp-orders/CO000001/ship': (request) => {
          shipped = new URL(request.url).pathname
          return json({
            orderNo: 'CO000001',
            webOrderNumber: 'W-000122',
            shippedAt: '2026-12-10T09:30:00Z',
            carrier: 'DMFL',
            billOfLading: 'BOL000001',
            packCount: 2,
            invoiceNumber: 'IN000001',
            invoiceAmount: 759.36,
            status: 'Invoiced',
            documents: [
              { id: 8, type: '856' },
              { id: 9, type: '810' },
            ],
          })
        },
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Ship order CO000001' }))
    const erp = screen.getByRole('region', { name: /^ERP/ })
    expect(await within(erp).findByRole('status')).toHaveTextContent(
      'Shipped by DMFL, BOL BOL000001, 2 packs. Invoice IN000001 $759.36. Order W-000122 is Invoiced. 856 and 810 written.',
    )
    expect(shipped).toBe('/api/v1/ops/erp-orders/CO000001/ship')
    expect(within(erp).getByRole('link', { name: 'W-000122' })).toHaveAttribute(
      'href',
      '/orders/W-000122',
    )
    expect(screen.queryByRole('button', { name: 'Ship order CO000001' })).not.toBeInTheDocument()
  })

  it('shows the 409 problem and keeps the button when the order has shipped already', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    stubFetch(
      opsRoutes({
        'POST /api/v1/ops/erp-orders/CO000001/ship': () =>
          json(
            {
              title: 'Conflict',
              status: 409,
              detail: 'Order CO000001 has shipped.',
              traceId: 'tt',
            },
            409,
            'application/problem+json',
          ),
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Ship order CO000001' }))
    expect(await screen.findByText(/Conflict: Order CO000001 has shipped/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Ship order CO000001' })).toBeEnabled()
  })

  it('offers no ship button for an order the snapshot shows as shipped', async () => {
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/erp-orders': () =>
          json({
            batches: [],
            orders: [
              {
                orno: 'CO000001',
                batchOrno: 'B0002',
                cuno: 'HOMETOWN',
                shipment: {
                  shippedAt: '2026-12-10T09:30:00Z',
                  carrier: 'DMFL',
                  billOfLading: 'BOL000001',
                  packCount: 1,
                },
              },
              { orno: 'CO000002', batchOrno: 'B0003', cuno: 'HOMETOWN' },
            ],
          }),
      }),
    )
    renderApp('/ops')
    expect(await screen.findByRole('button', { name: 'Ship order CO000002' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ship order CO000001' })).not.toBeInTheDocument()
  })

  it('posts a retry for a dead-lettered outbox row', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let retried: string | undefined
    stubFetch(
      opsRoutes({
        'POST /api/v1/ops/outbox/3/retry': (request) => {
          retried = new URL(request.url).pathname
          return json(outboxEntry({ status: 'Pending' }))
        },
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Retry outbox row 3' }))
    await vi.waitFor(() => expect(retried).toBe('/api/v1/ops/outbox/3/retry'))
  })

  it('offers no retry on a Done row and asks only for dead letters when toggled', async () => {
    const statuses: (string | null)[] = []
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/outbox': (request) => {
          statuses.push(new URL(request.url).searchParams.get('status'))
          return json([outboxEntry({ status: 'Done', step: 'Confirmed' })])
        },
      }),
    )
    renderApp('/ops')
    expect(await screen.findByText('B0001')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Retry outbox row/ })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('checkbox', { name: 'Dead letters only' }))
    await vi.waitFor(() => expect(statuses).toContain('Failed'))
  })

  it('filters the integration log by outcome and web order number', async () => {
    const queries: string[] = []
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/integration-log': (request) => {
          queries.push(new URL(request.url).search)
          return json([logRow])
        },
      }),
    )
    renderApp('/ops')
    await userEvent.selectOptions(await screen.findByLabelText('Outcome'), 'timeout')
    await userEvent.type(screen.getByLabelText('Web order number'), 'W-000123')
    await vi.waitFor(() => expect(queries).toContain('?outcome=timeout&webOrderNumber=W-000123'))
  })

  it('applies chaos settings with PUT', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let body: unknown
    stubFetch(
      opsRoutes({
        'PUT /api/v1/ops/chaos': async (request) => {
          body = await request.json()
          return json(body)
        },
      }),
    )
    renderApp('/ops')
    const latency = await screen.findByLabelText('Latency (ms)')
    await userEvent.clear(latency)
    await userEvent.type(latency, '3000')
    await userEvent.click(screen.getByRole('checkbox', { name: /Lose the next Confirm response/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }))
    await vi.waitFor(() =>
      expect(body).toEqual({
        latencyMs: 3000,
        errorRate: 0,
        down: false,
        timeoutAfterCommit: true,
      }),
    )
  })

  it('keeps saying the settings were applied after the form reloads the new values', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let current = { latencyMs: 0, errorRate: 0, down: false, timeoutAfterCommit: false }
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/chaos': () => json(current),
        'PUT /api/v1/ops/chaos': async (request) => {
          current = (await request.json()) as typeof current
          return json(current)
        },
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('checkbox', { name: 'ERP down' }))
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }))
    expect(await screen.findByText('Chaos settings applied.')).toBeInTheDocument()
    await vi.waitFor(() => expect(screen.getByRole('checkbox', { name: 'ERP down' })).toBeChecked())
    expect(screen.getByText('Chaos settings applied.')).toBeInTheDocument()
  })

  it('shows an alert, not a crash, when the ERP is unreachable for chaos', async () => {
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/chaos': () =>
          json({ title: 'ERP unavailable', status: 503, traceId: 'tt' }, 503),
      }),
    )
    renderApp('/ops')
    const chaos = await screen.findByRole('region', { name: 'Chaos controls' })
    expect(await within(chaos).findByRole('alert')).toHaveTextContent('ERP unavailable')
    expect(screen.getByRole('heading', { name: 'Reset demo' })).toBeInTheDocument()
  })

  it('switches pre-fix mode on', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let body: unknown
    stubFetch(
      opsRoutes({
        'PUT /api/v1/ops/demo-mode': async (request) => {
          body = await request.json()
          return json(body)
        },
      }),
    )
    renderApp('/ops')
    const prefix = await screen.findByRole('checkbox', { name: /Pre-fix mode \(Demo/ })
    await vi.waitFor(() => expect(prefix).toBeEnabled())
    await userEvent.click(prefix)
    await vi.waitFor(() => expect(body).toEqual({ naiveRetry: true }))
  })

  it('resets only after the confirmation and shows the counts and duration', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let resets = 0
    stubFetch(
      opsRoutes({
        'POST /api/v1/ops/reset': () => {
          resets += 1
          return json({ resetAt: '2026-12-01T12:00:00Z', durationMs: 840, counts: { orders: 0 } })
        },
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Reset demo' }))
    const dialog = await screen.findByRole('dialog', { name: 'Reset the demo?' })
    expect(dialog).toHaveTextContent('Orders, the cart, the logs and the chaos settings go.')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(resets).toBe(0)
    await userEvent.click(screen.getByRole('button', { name: 'Reset demo' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Yes, reset' }))
    expect(await screen.findByText('Reset in 840 ms.')).toBeInTheDocument()
    expect(screen.getByText('orders: 0')).toBeInTheDocument()
    expect(resets).toBe(1)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('applies a chaos preset with explicit values, refills the form and shows the banner', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let current = { latencyMs: 0, errorRate: 0, down: false, timeoutAfterCommit: false }
    const bodies: unknown[] = []
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/chaos': () => json(current),
        'PUT /api/v1/ops/chaos': async (request) => {
          current = (await request.json()) as typeof current
          bodies.push(current)
          return json(current)
        },
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Preset: ERP slow' }))
    expect(await screen.findByText('Chaos settings applied.')).toBeInTheDocument()
    expect(bodies[0]).toEqual({
      latencyMs: 3000,
      errorRate: 0,
      down: false,
      timeoutAfterCommit: false,
    })
    await vi.waitFor(() => expect(screen.getByLabelText('Latency (ms)')).toHaveValue(3000))
    expect(screen.getByText('Chaos on: 3000 ms latency')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Chaos: on' })).toHaveAttribute(
      'href',
      '#chaos-heading',
    )

    await userEvent.click(screen.getByRole('button', { name: 'Preset: ERP down' }))
    await vi.waitFor(() => expect(screen.getByRole('checkbox', { name: 'ERP down' })).toBeChecked())
    expect(bodies[1]).toEqual({ latencyMs: 0, errorRate: 0, down: true, timeoutAfterCommit: false })

    await userEvent.click(screen.getByRole('button', { name: 'Preset: lose the ERP response' }))
    expect(await screen.findByText('Chaos on: next Confirm response lost')).toBeInTheDocument()
    expect(bodies[2]).toEqual({ latencyMs: 0, errorRate: 0, down: false, timeoutAfterCommit: true })
  })

  it('clears chaos from the banner and hides it', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let current = { latencyMs: 0, errorRate: 0, down: true, timeoutAfterCommit: false }
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/chaos': () => json(current),
        'PUT /api/v1/ops/chaos': async (request) => {
          current = (await request.json()) as typeof current
          return json(current)
        },
      }),
    )
    renderApp('/ops')
    expect(await screen.findByText('Chaos on: ERP down')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Clear chaos' }))
    await vi.waitFor(() => expect(screen.queryByText(/^Chaos on:/)).not.toBeInTheDocument())
    expect(current).toEqual({ latencyMs: 0, errorRate: 0, down: false, timeoutAfterCommit: false })
    expect(screen.getByRole('link', { name: 'Chaos: off' })).toBeInTheDocument()
  })

  it('reports a failed Clear chaos once, in the chaos form, not again in the banner', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    stubFetch(
      opsRoutes({
        'GET /api/v1/ops/chaos': () =>
          json({ latencyMs: 0, errorRate: 0, down: true, timeoutAfterCommit: false }),
        'PUT /api/v1/ops/chaos': () =>
          json({ title: 'ERP unavailable', status: 503, traceId: 'tt' }, 503),
      }),
    )
    renderApp('/ops')
    await userEvent.click(await screen.findByRole('button', { name: 'Clear chaos' }))
    const chaos = screen.getByRole('region', { name: 'Chaos controls' })
    expect(await within(chaos).findByRole('alert')).toHaveTextContent('ERP unavailable')
    const banner = screen.getByText('Chaos on: ERP down').parentElement as HTMLElement
    expect(within(banner).queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows no banner while chaos is off, and overview tiles that link to their sections', async () => {
    stubFetch(opsRoutes({ 'GET /api/v1/ops/outbox': () => json([outboxEntry()]) }))
    renderApp('/ops')
    expect(await screen.findByRole('link', { name: 'Outbox failed: 1' })).toHaveAttribute(
      'href',
      '#outbox-heading',
    )
    expect(screen.getByRole('link', { name: 'Outbox pending: 0' })).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Agent: on' })).toHaveAttribute(
      'href',
      '#agent-heading',
    )
    expect(await screen.findByRole('link', { name: 'Chaos: off' })).toBeInTheDocument()
    expect(screen.queryByText(/^Chaos on:/)).not.toBeInTheDocument()
  })

  it('tells a buyer to sign in as the ops user and makes no ops calls', async () => {
    const fetchMock = stubFetch({ ...signedInRoutes })
    renderApp('/ops')
    expect(await screen.findByText(/The ops console needs the ops user\./)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sign in as Northwoods Ops.' })).toHaveAttribute(
      'href',
      '/sign-in',
    )
    const paths = fetchMock.mock.calls.map(
      ([input]) =>
        new URL(String(input instanceof Request ? input.url : input), 'http://x').pathname,
    )
    expect(paths.filter((path) => path.includes('/ops/'))).toEqual([])
  })

  it('tells a signed-out visitor the same', async () => {
    stubFetch({ ...signedOut })
    renderApp('/ops')
    expect(await screen.findByText(/The ops console needs the ops user\./)).toBeInTheDocument()
  })

  it('says in preview that the console needs the full version, and calls nothing', () => {
    const fetchMock = stubFetch({})
    render(
      <MemoryRouter>
        <OpsPage preview />
      </MemoryRouter>,
    )
    expect(screen.getByText(/needs the full version/)).toHaveTextContent('./dev.sh')
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
