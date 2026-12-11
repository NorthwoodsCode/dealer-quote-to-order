import type { BaseQueryFn, FetchArgs, FetchBaseQueryError } from '@reduxjs/toolkit/query'
import type { Backend, BackendMethod } from './Backend'

function toQueryString(params: Record<string, unknown> | undefined): string {
  if (!params) return ''
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== null) search.set(key, String(value))
  }
  const text = search.toString()
  return text ? `?${text}` : ''
}

/**
 * Builds the RTK Query base query over a {@link Backend}. A status of 400 or more becomes an RTK
 * error whose `data` is the problem body; a request that produced no answer becomes
 * `FETCH_ERROR`.
 */
export function createBackendBaseQuery(
  backend: Backend,
): BaseQueryFn<string | FetchArgs, unknown, FetchBaseQueryError> {
  return async (args) => {
    const {
      url,
      method = 'GET',
      body,
      params,
      headers,
    } = typeof args === 'string' ? { url: args } : args
    const path = url.replace(/^\/+/, '') + toQueryString(params)
    try {
      const response = await backend.request(
        method as BackendMethod,
        path,
        body,
        headers as Record<string, string> | undefined,
      )
      if (response.status >= 400) {
        return { error: { status: response.status, data: response.body } }
      }
      return { data: response.body ?? null }
    } catch (cause) {
      return { error: { status: 'FETCH_ERROR', error: String(cause) } }
    }
  }
}
