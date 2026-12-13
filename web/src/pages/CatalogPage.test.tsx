import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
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

  it('shows the result count, singular and plural', async () => {
    stubFetch({ ...signedOut, ...productsRoute })
    renderApp('/products')
    expect(await screen.findByText('2 products')).toBeInTheDocument()
  })

  it('says "1 product" for a single result', async () => {
    stubFetch({
      ...signedOut,
      'GET /api/v1/products': () => json({ items: [doorProduct], page: 1, pageSize: 12, total: 1 }),
    })
    renderApp('/products')
    expect(await screen.findByText('1 product')).toBeInTheDocument()
  })

  it('offers Clear filters only when a filter is set and resets category and search', async () => {
    const fetchMock = stubFetch({ ...signedOut, ...productsRoute })
    const { router } = renderApp('/products?category=trim&q=pine')
    await screen.findByText('Pine trim 1x4')
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: 'Clear filters' }))
    await waitFor(() => expect(router.state.location.search).toBe(''))
    expect(screen.getByRole('searchbox', { name: 'Search products' })).toHaveValue('')
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
    await waitFor(() => {
      const urls = fetchMock.mock.calls.map(([input]) => (input as Request).url)
      expect(urls.at(-1)).not.toContain('category=')
    })
  })

  it('hides Clear filters when nothing is set', async () => {
    stubFetch({ ...signedOut, ...productsRoute })
    renderApp('/products')
    await screen.findByText('Pine trim 1x4')
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
  })

  it('shows an empty state with a next action when nothing matches', async () => {
    stubFetch({
      ...signedOut,
      'GET /api/v1/products': () => json({ items: [], page: 1, pageSize: 12, total: 0 }),
    })
    renderApp('/products?q=zzz')
    expect(
      await screen.findByText('No products match. Clear filters or try another word.'),
    ).toBeInTheDocument()
    expect(screen.getByText('0 products')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Clear filters' })).toBeInTheDocument()
  })

  it('marks the product region busy with text-free skeletons while loading', async () => {
    stubFetch({
      ...signedOut,
      'GET /api/v1/products': () => new Promise<Response>(() => undefined),
    })
    renderApp('/products')
    const busy = await waitFor(() => {
      const region = document.querySelector('[aria-busy="true"]')
      expect(region).not.toBeNull()
      return region as HTMLElement
    })
    expect(busy.querySelectorAll('[aria-hidden="true"]').length).toBeGreaterThan(0)
    expect(busy).toHaveTextContent('')
    expect(screen.queryByText(/Loading products/)).not.toBeInTheDocument()
  })

  it('draws a hidden glyph beside each category name', async () => {
    stubFetch({ ...signedOut, ...productsRoute })
    renderApp('/products')
    await screen.findByText('Pine trim 1x4')
    const shapes = [...document.querySelectorAll('svg[data-shape]')].map((n) =>
      n.getAttribute('data-shape'),
    )
    expect(shapes).toEqual(['trim', 'door'])
    expect(screen.getByText('TRIM-PINE-1X4 · Trim')).toBeInTheDocument()
  })
})
