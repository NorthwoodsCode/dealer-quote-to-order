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

  it('shows the problem when the order is missing', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders/W-999999': () =>
        json({ title: 'Order not found', status: 404, traceId: 't' }, 404),
    })
    renderApp('/orders/W-999999')
    expect(await screen.findByRole('alert')).toHaveTextContent('Order not found')
  })
})
