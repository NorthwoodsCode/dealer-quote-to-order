import type { BaseQueryApi } from '@reduxjs/toolkit/query'
import { describe, expect, it, vi } from 'vitest'
import type { Backend } from './Backend'
import { createBackendBaseQuery } from './baseQuery'
import { httpBackend } from './httpBackend'
import { json } from '../test/renderApp'

const api = {} as BaseQueryApi

function queryOver(backend: Backend) {
  const baseQuery = createBackendBaseQuery(backend)
  return (args: Parameters<typeof baseQuery>[0]) => baseQuery(args, api, {})
}

describe('createBackendBaseQuery', () => {
  it('returns the body of a successful answer as data', async () => {
    const request = vi.fn(async () => ({ status: 200, body: { ok: true } }))
    expect(await queryOver({ request })('api/v1/settings')).toEqual({ data: { ok: true } })
    expect(request).toHaveBeenCalledWith('GET', 'api/v1/settings', undefined, undefined)
  })

  it('returns null data for an answer without a body', async () => {
    const request = vi.fn(async () => ({ status: 204 }))
    expect(
      await queryOver({ request })({ url: 'api/v1/sessions/current', method: 'DELETE' }),
    ).toEqual({
      data: null,
    })
  })

  it.each([400, 401, 404, 503])(
    'maps status %i to an RTK error carrying the problem',
    async (status) => {
      const problem = { title: 'No', status, traceId: 't' }
      const request = vi.fn(async () => ({ status, body: problem }))
      expect(await queryOver({ request })('x')).toEqual({ error: { status, data: problem } })
    },
  )

  it('does not treat 399 as an error', async () => {
    const request = vi.fn(async () => ({ status: 399, body: 'x' }))
    expect(await queryOver({ request })('x')).toEqual({ data: 'x' })
  })

  it('builds the query string from params, skipping undefined values, and strips a leading slash', async () => {
    const request = vi.fn(async () => ({ status: 200, body: [] }))
    await queryOver({ request })({
      url: '/api/v1/products',
      params: { q: 'door', category: undefined, page: 2 },
    })
    expect(request).toHaveBeenCalledWith(
      'GET',
      'api/v1/products?q=door&page=2',
      undefined,
      undefined,
    )
  })

  it('passes method, body and headers through', async () => {
    const request = vi.fn(async () => ({ status: 202, body: {} }))
    await queryOver({ request })({
      url: 'api/v1/orders',
      method: 'POST',
      body: { poNumber: 'PO' },
      headers: { 'Idempotency-Key': 'abcdefgh' },
    })
    expect(request).toHaveBeenCalledWith(
      'POST',
      'api/v1/orders',
      { poNumber: 'PO' },
      {
        'Idempotency-Key': 'abcdefgh',
      },
    )
  })

  it('maps a thrown error to FETCH_ERROR', async () => {
    const request = vi.fn(async () => {
      throw new TypeError('Failed to fetch')
    })
    expect(await queryOver({ request })('x')).toEqual({
      error: { status: 'FETCH_ERROR', error: 'TypeError: Failed to fetch' },
    })
  })
})

describe('httpBackend', () => {
  it('sends credentials, the anti-forgery header, the JSON body and extra headers', async () => {
    document.cookie = 'XSRF-TOKEN=tok%20en'
    let seen: Request | undefined
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: Request) => {
        seen = input
        return json({ ok: 1 }, 201)
      }),
    )
    const response = await httpBackend.request(
      'POST',
      'api/v1/sessions',
      { email: 'a@b' },
      {
        'Idempotency-Key': 'k',
      },
    )
    expect(response).toEqual({ status: 201, body: { ok: 1 } })
    expect(new URL(seen!.url).pathname).toBe('/api/v1/sessions')
    expect(seen!.method).toBe('POST')
    expect(seen!.credentials).toBe('include')
    expect(seen!.headers.get('X-XSRF-TOKEN')).toBe('tok en')
    expect(seen!.headers.get('Idempotency-Key')).toBe('k')
    expect(seen!.headers.get('Content-Type')).toBe('application/json')
    expect(await seen!.clone().json()).toEqual({ email: 'a@b' })
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT'
  })

  it('returns an undefined body for an empty answer and the text for a non-JSON one', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => new Response(null, { status: 204 })),
    )
    expect(await httpBackend.request('DELETE', 'api/v1/sessions/current')).toEqual({
      status: 204,
      body: undefined,
    })
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => new Response('oops', { status: 502 })),
    )
    expect(await httpBackend.request('GET', 'health')).toEqual({ status: 502, body: 'oops' })
  })
})
