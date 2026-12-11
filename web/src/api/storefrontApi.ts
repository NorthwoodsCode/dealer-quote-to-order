import { createApi, fetchBaseQuery } from '@reduxjs/toolkit/query/react'
import type { components } from './schema'
import { readXsrfToken } from './xsrf'

export type Health = components['schemas']['Health']
export type Settings = components['schemas']['Settings']
export type SessionOption = components['schemas']['SessionOption']
export type Session = components['schemas']['Session']
export type CreateSessionRequest = components['schemas']['CreateSessionRequest']
export type Problem = components['schemas']['Problem']

const baseQuery = fetchBaseQuery({
  baseUrl: '/',
  credentials: 'include',
  prepareHeaders: (headers) => {
    const token = readXsrfToken()
    if (token) headers.set('X-XSRF-TOKEN', token)
    return headers
  },
})

export const storefrontApi = createApi({
  reducerPath: 'storefrontApi',
  baseQuery,
  tagTypes: ['Session'],
  endpoints: (build) => ({
    getHealth: build.query<Health, void>({ query: () => 'health' }),
    getSettings: build.query<Settings, void>({ query: () => 'api/v1/settings' }),
    getSessionOptions: build.query<SessionOption[], void>({
      query: () => 'api/v1/sessions/options',
    }),
    // The contract answers 401 when nobody is signed in; the UI treats that as data null.
    getCurrentSession: build.query<Session | null, void>({
      queryFn: async (_arg, api, extraOptions) => {
        const result = await baseQuery('api/v1/sessions/current', api, extraOptions)
        if (result.error && result.error.status === 401) {
          return { data: null }
        }
        return result.error ? { error: result.error } : { data: result.data as Session }
      },
      providesTags: ['Session'],
    }),
    createSession: build.mutation<Session, CreateSessionRequest>({
      query: (body) => ({ url: 'api/v1/sessions', method: 'POST', body }),
      invalidatesTags: ['Session'],
    }),
    deleteSession: build.mutation<void, void>({
      query: () => ({ url: 'api/v1/sessions/current', method: 'DELETE' }),
      invalidatesTags: ['Session'],
    }),
  }),
})

export const {
  useGetHealthQuery,
  useGetSettingsQuery,
  useGetSessionOptionsQuery,
  useGetCurrentSessionQuery,
  useCreateSessionMutation,
  useDeleteSessionMutation,
} = storefrontApi

export function describeProblem(error: unknown): string {
  if (typeof error === 'object' && error !== null && 'data' in error) {
    const data = (error as { data?: Partial<Problem> }).data
    if (data && typeof data.title === 'string') {
      return data.detail ? `${data.title}: ${data.detail}` : data.title
    }
  }
  return 'The request failed. Check that the Api is running.'
}
