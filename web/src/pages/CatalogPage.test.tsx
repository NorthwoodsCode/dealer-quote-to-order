import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { buyerSession, doorProduct, priceResult, stockedProduct } from '../test/fixtures'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

const productsRoute = {
  'GET /api/v1/products': () =>
    json({ items: [stockedProduct, doorProduct], page: 1, pageSize: 12, total: 2 }),
}

describe('CatalogPage', () => {
  it('lists products and hides prices when signed out', async () => {
    const fetchMock = stubFetch({ ...signedOut, ...productsRoute })
    renderApp('/products')
    expect(await screen.findByText('Pine trim 1x4')).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'Sign in to see prices' })).toHaveLength(2)
    expect(screen.getByRole('link', { name: 'Configure' })).toHaveAttribute(
      'href',
      '/configure/entry-door',
    )
    expect(screen.getByRole('link', { name: 'View product' })).toHaveAttribute(
      'href',
      '/products/TRIM-PINE-1X4',
    )
    expect(screen.getByText(/Page 1 of 1/)).toBeInTheDocument()
    const paths = fetchMock.mock.calls.map(([input]) => new URL((input as Request).url).pathname)
    expect(paths).not.toContain('/api/v1/realtimepricing')
  })

  it('shows prices per unit when signed in', async () => {
    let body: unknown
    stubFetch({
      'GET /api/v1/sessions/current': () => json(buyerSession),
      ...productsRoute,
      'POST /api/v1/realtimepricing': async (request) => {
        body = await request.json()
        return json({
          results: [priceResult('TRIM-PINE-1X4', 5.5), priceResult('ENTRY-DOOR-SYS', 600)],
        })
      },
    })
    renderApp('/products')
    expect(await screen.findByText('from $5.50 per EA')).toBeInTheDocument()
    expect(screen.getByText('from $600.00 per EA')).toBeInTheDocument()
    expect(body).toEqual({
      lines: [
        { productId: 'TRIM-PINE-1X4', uom: 'EA', qty: 1 },
        { productId: 'ENTRY-DOOR-SYS', uom: 'EA', qty: 1 },
      ],
    })
  })

  it('passes the category filter to the Api', async () => {
    const fetchMock = stubFetch({ ...signedOut, ...productsRoute })
    renderApp('/products?category=trim&page=1')
    await screen.findByText('Pine trim 1x4')
    const urls = fetchMock.mock.calls.map(([input]) => (input as Request).url)
    expect(urls.some((u) => u.includes('category=trim'))).toBe(true)
    expect(screen.getByRole('button', { name: 'Trim' })).toHaveAttribute('aria-pressed', 'true')
  })
})
