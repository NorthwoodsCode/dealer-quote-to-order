import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { signedInRoutes } from '../test/fixtures'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

const summary = (n: number, submittedAt: string, status: string) => ({
  webOrderNumber: `W-00000${n}`,
  status,
  poNumber: `PO-${n}`,
  source: 'web',
  total: 10 * n,
  currency: 'USD',
  submittedAt,
})

describe('OrdersPage', () => {
  it('lists orders newest first with links', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders': () =>
        json([
          summary(1, '2026-12-01T10:00:00Z', 'Queued'),
          summary(2, '2026-12-02T10:00:00Z', 'Shipped'),
        ]),
    })
    renderApp('/orders')
    const links = await screen.findAllByRole('link', { name: /^W-00000/ })
    expect(links.map((l) => l.textContent)).toEqual(['W-000002', 'W-000001'])
    expect(links[0]).toHaveAttribute('href', '/orders/W-000002')
    expect(screen.getByText('Shipped')).toBeInTheDocument()
    expect(screen.getByText('$20.00')).toBeInTheDocument()
  })

  it('marks an order an agent prepared', async () => {
    stubFetch({
      ...signedInRoutes,
      'GET /api/v1/orders': () =>
        json([{ ...summary(1, '2026-12-01T10:00:00Z', 'Queued'), source: 'agent' }]),
    })
    renderApp('/orders')
    expect(await screen.findByText(/\(Agent\)/)).toBeInTheDocument()
  })

  it('shows an empty state', async () => {
    stubFetch({ ...signedInRoutes, 'GET /api/v1/orders': () => json([]) })
    renderApp('/orders')
    expect(await screen.findByText(/not placed any orders/)).toBeInTheDocument()
  })

  it('asks to sign in when signed out', async () => {
    stubFetch({ ...signedOut })
    renderApp('/orders')
    expect(await screen.findByText(/to see your orders/)).toBeInTheDocument()
  })
})
