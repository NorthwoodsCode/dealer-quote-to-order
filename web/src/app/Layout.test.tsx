import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

const BADGE = 'Demo: fictional company and data'

describe('Layout', () => {
  it.each(['/', '/sign-in', '/no-such-page'])('shows the brand and badge on %s', async (path) => {
    stubFetch({ ...signedOut })
    renderApp(path)
    expect(screen.getByRole('link', { name: 'Northwoods Demo Supply' })).toHaveAttribute(
      'href',
      '/',
    )
    expect(screen.getByText(BADGE)).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Sign in as…' })).toBeInTheDocument()
    expect(screen.getByText(/All data is synthetic/)).toBeInTheDocument()
  })

  it('shows the signed-in user and signs out', async () => {
    let signedIn = true
    const fetchMock = stubFetch({
      'GET /api/v1/sessions/current': () =>
        signedIn
          ? json({
              user: { email: 'b@example.test', displayName: 'Pat Buyer', role: 'buyer' },
              customer: { id: 'c1', name: 'Pine Ridge Builders' },
            })
          : json({ title: 'Unauthorized', status: 401, traceId: 't' }, 401),
      'DELETE /api/v1/sessions/current': () => {
        signedIn = false
        return new Response(null, { status: 204 })
      },
    })
    renderApp('/no-such-page')
    expect(await screen.findByText(/Signed in as Pat Buyer \(buyer\)/)).toHaveTextContent(
      'Pine Ridge Builders',
    )
    screen.getByRole('button', { name: 'Sign out' }).click()
    expect(await screen.findByRole('link', { name: 'Sign in as…' })).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalled()
  })
})

describe('Layout in full mode', () => {
  it('offers no tour, even when the URL names a stop', async () => {
    stubFetch({ ...signedOut })
    renderApp('/?tour=welcome')
    expect(await screen.findByRole('link', { name: 'Sign in as…' })).toBeInTheDocument()
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(screen.queryByRole('link', { name: 'Take the tour' })).toBeNull()
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
  })
})

describe('Layout theme control', () => {
  it('offers the Dark theme switch in the header', () => {
    stubFetch({ ...signedOut })
    renderApp('/')
    expect(screen.getByRole('switch', { name: 'Dark theme' })).toBeInTheDocument()
  })
})

describe('Layout navigation', () => {
  it('links the storefront pages and shows the cart line count when signed in', async () => {
    stubFetch({
      'GET /api/v1/sessions/current': () =>
        json({
          user: { email: 'b@example.test', displayName: 'Pat Buyer', role: 'buyer' },
          customer: { id: 'c1', name: 'Pine Ridge Builders' },
        }),
      'GET /api/v1/carts/current': () =>
        json({
          id: 'cart-1',
          customerId: 'c1',
          shipToId: 's1',
          currency: 'USD',
          updatedAt: '2026-12-01T12:00:00Z',
          lines: [
            { id: 'l1', productId: 'A', productName: 'A', uom: 'EA', qty: 1 },
            { id: 'l2', productId: 'B', productName: 'B', uom: 'EA', qty: 1 },
          ],
        }),
    })
    renderApp('/no-such-page')
    const nav = screen.getByRole('navigation', { name: 'Main' })
    expect(within(nav).getByRole('link', { name: 'Products' })).toHaveAttribute('href', '/products')
    expect(within(nav).getByRole('link', { name: 'Configure a door' })).toHaveAttribute(
      'href',
      '/configure/entry-door',
    )
    expect(within(nav).getByRole('link', { name: 'Orders' })).toHaveAttribute('href', '/orders')
    expect(await within(nav).findByLabelText('2 lines in cart')).toHaveTextContent('2')
  })
})
