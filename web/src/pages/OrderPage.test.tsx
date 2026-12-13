import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { signedInRoutes } from '../test/fixtures'
import { json, renderApp, stubFetch } from '../test/renderApp'

const order = {
  webOrderNumber: 'W-000123',
  status: 'Submitted',
  source: 'web',
  poNumber: 'PO-77',
  jobName: 'Lake house',
  customer: { id: 'C-100', name: 'Pine Ridge Builders' },
  shipTo: { id: 'S-1', name: 'Pine Ridge Yard' },
  lines: [
    {
      lineNumber: 1,
      productId: 'TRIM-PINE-1X4',
      productName: 'Pine trim 1x4',
      uom: 'EA',
      qty: 2,
      unitPrice: 5,
      extendedPrice: 10,
    },
  ],
  total: 10,
  currency: 'USD',
  erpOrderNumber: 'CO000123',
  submittedAt: '2026-12-01T12:00:00Z',
  timeline: [
    { at: '2026-12-01T12:00:00Z', step: 'Received', message: 'Order received', traceId: 'abc123' },
    { at: '2026-12-01T12:00:02Z', step: 'Confirmed', message: 'ERP confirmed' },
  ],
}

describe('OrderPage', () => {
  it('labels the source of an agent-prepared order', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000123': () => json({ ...order, source: 'agent' }),
    })
    renderApp('/orders/W-000123')
    expect(await screen.findByText('Agent')).toBeInTheDocument()
    expect(screen.getByText('Source')).toBeInTheDocument()
  })

  it('shows status, ERP order number, lines and the timeline', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/orders/W-000123': () => json(order) })
    renderApp('/orders/W-000123')
    expect(await screen.findByRole('heading', { name: 'Order W-000123' })).toBeInTheDocument()
    expect(screen.getByText('Submitted')).toBeInTheDocument()
    expect(screen.getByText(/ERP order CO000123/)).toBeInTheDocument()
    expect(screen.getByText('ERP: simulated')).toBeInTheDocument()
    expect(screen.getByText('PO-77')).toBeInTheDocument()
    expect(screen.getByText('Lake house')).toBeInTheDocument()
    expect(screen.getByText('Pine Ridge Yard')).toBeInTheDocument()
    expect(screen.getByText('Total: $10.00')).toBeInTheDocument()
    const timeline = screen.getAllByRole('table')[1]
    expect(within(timeline).getByText('ERP confirmed')).toBeInTheDocument()
    expect(within(timeline).getByText('abc123').tagName).toBe('CODE')
    expect(screen.getByRole('link', { name: 'Keep shopping' })).toHaveAttribute('href', '/products')
  })

  it('polls while Queued and shows the Submitted order once the ERP took it', async () => {
    let calls = 0
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000123': () => {
        calls += 1
        return json(
          calls < 2
            ? { ...order, status: 'Queued', erpOrderNumber: undefined }
            : { ...order, status: 'Submitted' },
        )
      },
    })
    renderApp('/orders/W-000123')
    expect(await screen.findByText('Queued: waiting for the ERP')).toBeInTheDocument()
    expect(await screen.findByText(/ERP order CO000123/, {}, { timeout: 4000 })).toBeInTheDocument()
    expect(screen.queryByText('Queued: waiting for the ERP')).not.toBeInTheDocument()
    const settled = calls
    await new Promise((resolve) => setTimeout(resolve, 1300))
    expect(calls).toBe(settled)
  })

  it('stops polling when the order cannot be loaded', async () => {
    let calls = 0
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000404': () => {
        calls += 1
        return json(
          { title: 'Not found', status: 404, detail: 'No order W-000404.', traceId: 'deadbeef' },
          404,
          'application/problem+json',
        )
      },
    })
    renderApp('/orders/W-000404')
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Not found: No order W-000404.')
    expect(alert).toHaveTextContent('Trace id deadbeef')
    const settled = calls
    await new Promise((resolve) => setTimeout(resolve, 1300))
    expect(calls).toBe(settled)
  })

  it('explains a dead-lettered order and shows retry and naive-retry events like any row', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000123': () =>
        json({
          ...order,
          status: 'DeadLettered',
          erpOrderNumber: undefined,
          timeline: [
            ...order.timeline,
            { at: '2026-12-01T12:01:00Z', step: 'RetryRequested', message: 'Retry requested' },
            {
              at: '2026-12-01T12:01:01Z',
              step: 'NaiveRetry',
              message: 'NaiveRetry: restarting from AddBatchHead',
            },
          ],
        }),
    })
    renderApp('/orders/W-000123')
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'The ERP did not take this order; an operator can retry it from the ops console.',
    )
    const timeline = screen.getAllByRole('table')[1]
    expect(within(timeline).getByText('RetryRequested')).toBeInTheDocument()
    expect(
      within(timeline).getByText('NaiveRetry: restarting from AddBatchHead'),
    ).toBeInTheDocument()
    expect(within(timeline).getByText('abc123')).toHaveAttribute('title', 'abc123')
  })

  it('shows the problem when the order is missing', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-999999': () =>
        json({ title: 'Order not found', status: 404, traceId: 't' }, 404),
    })
    renderApp('/orders/W-999999')
    expect(await screen.findByRole('alert')).toHaveTextContent('Order not found')
  })

  it('shows the shipment, the SSCCs, the invoice and the EDI source of a shipped partner order', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000123': () =>
        json({
          ...order,
          status: 'Invoiced',
          source: 'edi',
          partnerId: 'BIGBOX',
          shipment: {
            shippedAt: '2026-12-10T10:00:00Z',
            carrier: 'DMFL',
            carrierName: 'Demo Freight Lines',
            billOfLading: 'BOL000123',
            packCount: 2,
            ssccs: ['009999990000000011', '009999990000000028'],
          },
          invoice: {
            invoicedAt: '2026-12-10T10:00:01Z',
            invoiceNumber: 'IN000001',
            amount: 759.36,
            currency: 'USD',
          },
        }),
    })
    renderApp('/orders/W-000123')
    expect(await screen.findByText('Invoiced')).toBeInTheDocument()
    const shipment = screen.getByRole('region', { name: 'Shipment' })
    expect(within(shipment).getByText('Demo Freight Lines (DMFL)')).toBeInTheDocument()
    expect(within(shipment).getByText('BOL000123')).toBeInTheDocument()
    expect(within(shipment).getByText('009999990000000028')).toBeInTheDocument()
    const invoice = screen.getByRole('region', { name: 'Invoice' })
    expect(within(invoice).getByText('IN000001')).toBeInTheDocument()
    expect(within(invoice).getByText('$759.36')).toBeInTheDocument()
    expect(screen.getByText(/EDI 850 from BIGBOX/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'EDI documents' })).toHaveAttribute(
      'href',
      '/ops/edi?webOrderNumber=W-000123',
    )
  })

  it('shows a shipment without a carrier name or SSCCs, and no sections for a web order', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-000123': () =>
        json({
          ...order,
          status: 'Shipped',
          shipment: {
            shippedAt: '2026-12-10T10:00:00Z',
            carrier: 'DMFL',
            billOfLading: 'BOL000123',
            packCount: 1,
          },
        }),
    })
    renderApp('/orders/W-000123')
    const shipment = await screen.findByRole('region', { name: 'Shipment' })
    expect(within(shipment).getByText('DMFL')).toBeInTheDocument()
    expect(within(shipment).queryByText('SSCC-18')).not.toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Invoice' })).not.toBeInTheDocument()
    expect(screen.queryByText(/EDI 850 from/)).not.toBeInTheDocument()
  })
})
