import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

const options = [
  {
    email: 'pat@example.test',
    displayName: 'Pat Buyer',
    role: 'buyer',
    customerName: 'Pine Ridge Builders',
  },
  { email: 'ops@example.test', displayName: 'Olive Ops', role: 'ops' },
]

afterEach(() => {
  document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT'
})

describe('SignInPage', () => {
  it('lists the options and posts the chosen email with the XSRF header', async () => {
    document.cookie = 'XSRF-TOKEN=token-123'
    let body: unknown
    let xsrf: string | null = null
    const fetchMock = stubFetch({
      ...signedOut,
      'GET /api/v1/sessions/options': () => json(options),
      'POST /api/v1/sessions': async (request) => {
        body = await request.json()
        xsrf = request.headers.get('X-XSRF-TOKEN')
        return json({ user: options[0] }, 201)
      },
    })
    renderApp('/sign-in')

    expect(await screen.findByRole('heading', { name: 'Sign in as…' })).toBeInTheDocument()
    const pat = await screen.findByRole('button', { name: /Pat Buyer/ })
    expect(pat).toHaveTextContent('Pine Ridge Builders')
    expect(screen.getByRole('button', { name: /Olive Ops/ })).toBeInTheDocument()

    await userEvent.click(pat)

    await waitFor(() => expect(body).toEqual({ email: 'pat@example.test' }))
    expect(xsrf).toBe('token-123')
    const post = fetchMock.mock.calls
      .map(([input]) => input as Request)
      .find((request) => request.method === 'POST')
    expect(new URL(post!.url).pathname).toBe('/api/v1/sessions')
    expect(
      await screen.findByRole('heading', { name: 'Dealer quote-to-order demo' }),
    ).toBeInTheDocument()
  })

  it('shows the problem title and detail when sign-in fails', async () => {
    stubFetch({
      ...signedOut,
      'GET /api/v1/sessions/options': () => json(options),
      'POST /api/v1/sessions': () =>
        json(
          {
            title: 'No such user',
            detail: 'No seeded user has that email',
            status: 404,
            traceId: 't',
          },
          404,
          'application/problem+json',
        ),
    })
    renderApp('/sign-in')
    await userEvent.click(await screen.findByRole('button', { name: /Olive Ops/ }))
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'No such user: No seeded user has that email',
    )
  })
})
