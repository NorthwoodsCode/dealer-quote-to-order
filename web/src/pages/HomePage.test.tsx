import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

describe('HomePage', () => {
  it('shows unreachable when the health request rejects', async () => {
    stubFetch({
      ...signedOut,
      'GET /health': () => {
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/')
    expect(await screen.findByText(/unreachable/)).toBeInTheDocument()
  })

  it('shows health and settings', async () => {
    stubFetch({
      ...signedOut,
      'GET /health': () =>
        json({
          status: 'ok',
          service: 'api',
          version: '0.1.0',
          database: 'ok',
          time: '2026-01-01T00:00:00Z',
        }),
      'GET /api/v1/settings': () =>
        json({
          realTimePricing: true,
          realTimeInventory: false,
          storefrontAccess: 'NoSignInRequired',
          enableWebMcpTools: false,
          brand: 'Northwoods Demo Supply',
          demoBadge: 'Demo: fictional company and data',
        }),
    })
    renderApp('/')
    expect(await screen.findByText('0.1.0')).toBeInTheDocument()
    expect(await screen.findByText('NoSignInRequired')).toBeInTheDocument()
  })

  it('has a hero with the two main links, the order flow and the status row', async () => {
    stubFetch({ ...signedOut })
    renderApp('/')
    expect(
      screen.getByRole('heading', { level: 1, name: 'Dealer quote-to-order demo' }),
    ).toBeVisible()
    const main = within(screen.getByRole('main'))
    expect(main.getByRole('link', { name: 'Configure a door' })).toHaveAttribute(
      'href',
      '/configure/entry-door',
    )
    expect(main.getByRole('link', { name: 'Browse products' })).toHaveAttribute('href', '/products')
    const flow = screen.getByRole('list', { name: 'Order flow' })
    expect(within(flow).getAllByRole('listitem')).toHaveLength(5)
    const status = screen.getByRole('region', { name: 'System status' })
    expect(within(status).getByRole('heading', { level: 2, name: 'Api health' })).toBeVisible()
    expect(within(status).getByRole('heading', { level: 2, name: 'Demo settings' })).toBeVisible()
    expect(await screen.findByText(/unreachable|Loading/)).toBeInTheDocument()
  })

  it('keeps the three call-to-action headings', () => {
    stubFetch({ ...signedOut })
    renderApp('/')
    for (const name of ['Browse products', 'Configure a door', 'Your cart']) {
      expect(screen.getByRole('heading', { level: 2, name })).toBeVisible()
    }
  })
})
