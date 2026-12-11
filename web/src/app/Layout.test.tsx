import { screen } from '@testing-library/react'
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
