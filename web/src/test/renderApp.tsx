import { render } from '@testing-library/react'
import { Provider } from 'react-redux'
import { RouterProvider } from 'react-router'
import { vi } from 'vitest'
import { makeMemoryRouter } from '../app/router'
import { makeStore } from '../app/store'

export type Handler = (request: Request) => Response | Promise<Response>

export function json(body: unknown, status = 200, contentType = 'application/json'): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } })
}

export function stubFetch(routes: Record<string, Handler>) {
  const mock = vi.fn(async (input: Request | string | URL, init?: RequestInit) => {
    const request = input instanceof Request ? input : new Request(input, init)
    const url = new URL(request.url)
    const handler = routes[`${request.method} ${url.pathname}`]
    if (!handler) return json({ title: 'Not found', status: 404, traceId: 'test' }, 404)
    return handler(request)
  })
  vi.stubGlobal('fetch', mock)
  return mock
}

export function renderApp(path: string) {
  const router = makeMemoryRouter([path])
  const store = makeStore()
  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  )
  return { router, store }
}

export const signedOut: Record<string, Handler> = {
  'GET /api/v1/sessions/current': () =>
    json({ title: 'Unauthorized', status: 401, traceId: 'test' }, 401, 'application/problem+json'),
}
