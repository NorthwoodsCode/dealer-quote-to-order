import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { cartLine, priceResult, signedInRoutes, stockedProduct } from '../test/fixtures'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

const productRoutes = {
  'GET /api/v1/products/TRIM-PINE-1X4': () => json(stockedProduct),
  'POST /api/v1/realtimeinventory': () =>
    json({
      results: [
        {
          productId: 'TRIM-PINE-1X4',
          warehouses: [
            { warehouseId: 'W1', name: 'Main yard', available: 40, uom: 'EA' },
            { warehouseId: 'W2', name: 'North yard', available: 0, uom: 'EA' },
          ],
          source: 'live',
          asOf: '2026-12-01T12:00:00Z',
        },
      ],
    }),
}

describe('ProductPage', () => {
  it('hides prices and the add button when signed out', async () => {
    stubFetch({ ...signedOut, ...productRoutes })
    renderApp('/products/TRIM-PINE-1X4')
    expect(await screen.findByRole('heading', { name: 'Pine trim 1x4' })).toBeInTheDocument()
    expect(await screen.findByText('Out of stock')).toBeInTheDocument()
    expect(screen.getByText('Main yard')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Sign in to see prices' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add to cart' })).not.toBeInTheDocument()
  })

  it('shows the price and adds to the cart', async () => {
    document.cookie = 'XSRF-TOKEN=tok-1'
    let body: unknown
    let xsrf: string | null = null
    stubFetch({
      ...signedInRoutes,
      ...productRoutes,
      'POST /api/v1/realtimepricing': () =>
        json({
          results: [
            priceResult('TRIM-PINE-1X4', 4.5, {
              listPrice: 5,
              breaks: [{ minQty: 10, unitPrice: 4 }],
            }),
          ],
        }),
      'POST /api/v1/carts/current/cartlines': async (request) => {
        body = await request.json()
        xsrf = request.headers.get('x-xsrf-token')
        return json(cartLine, 201)
      },
    })
    renderApp('/products/TRIM-PINE-1X4')
    expect(await screen.findByText('$4.50 per EA')).toBeInTheDocument()
    expect(screen.getByLabelText('List price')).toHaveTextContent('$5.00')
    expect(screen.getByRole('table', { name: 'Quantity breaks' })).toBeInTheDocument()
    expect(screen.getAllByText('ERP: simulated').length).toBeGreaterThan(0)

    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'Add to cart' }))
    expect(await screen.findByRole('link', { name: 'Go to cart' })).toHaveAttribute('href', '/cart')
    expect(body).toEqual({ productId: 'TRIM-PINE-1X4', uom: 'EA', qty: 1 })
    expect(xsrf).toBe('tok-1')
  })
})
