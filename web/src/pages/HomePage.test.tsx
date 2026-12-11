import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'

describe('HomePage', () => {
  it('shows unreachable when the health request rejects', async () => {
    stubFetch({
      ...signedOut,
      'GET /health': () => {
        throw new TypeError('Failed to fetch')
      },
    })
    renderApp('/')
    expect(await screen.findByText(/unreachable/)).toBeInTheDocument()
  })

  it('shows health and settings', async () => {
    stubFetch({
      ...signedOut,
      'GET /health': () =>
        json({
          status: 'ok',
          service: 'api',
          version: '0.1.0',
          database: 'ok',
          time: '2026-01-01T00:00:00Z',
        }),
      'GET /api/v1/settings': () =>
        json({
          realTimePricing: true,
          realTimeInventory: false,
          storefrontAccess: 'NoSignInRequired',
          enableWebMcpTools: false,
          brand: 'Northwoods Demo Supply',
          demoBadge: 'Demo: fictional company and data',
        }),
    })
    renderApp('/')
    expect(await screen.findByText('0.1.0')).toBeInTheDocument()
    expect(await screen.findByText('NoSignInRequired')).toBeInTheDocument()
  })
})
