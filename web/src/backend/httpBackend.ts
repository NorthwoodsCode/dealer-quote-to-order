import { readXsrfToken } from '../api/xsrf'
import { newTraceparent } from '../lib/trace'
import type { Backend, BackendMethod, BackendResponse } from './Backend'

function parseBody(text: string): unknown {
  if (text.length === 0) return undefined
  try {
    return JSON.parse(text)
  } catch {
    return text
  }
}

/** Sends the contract requests to the Api over `fetch`, with cookies and the anti-forgery header. */
export const httpBackend: Backend = {
  async request(
    method: BackendMethod,
    path: string,
    body?: unknown,
    headers?: Record<string, string>,
  ): Promise<BackendResponse> {
    const requestHeaders = new Headers(headers)
    const token = readXsrfToken()
    if (token) requestHeaders.set('X-XSRF-TOKEN', token)
    requestHeaders.set('traceparent', newTraceparent())
    if (body !== undefined) requestHeaders.set('Content-Type', 'application/json')
    const response = await fetch(
      new Request(`/${path}`, {
        method,
        headers: requestHeaders,
        credentials: 'include',
        body: body === undefined ? undefined : JSON.stringify(body),
      }),
    )
    return { status: response.status, body: parseBody(await response.text()) }
  },
}
