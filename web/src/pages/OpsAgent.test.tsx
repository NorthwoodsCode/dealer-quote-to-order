import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { json, renderApp, stubFetch, type Handler } from '../test/renderApp'

const caps = { maxLineQuantity: 500, maxCartLines: 25, rateLimitPerMinute: 60 }

const auditRow = {
  id: 9,
  at: '2026-12-11T10:00:00Z',
  channel: 'replay',
  tool: 'set_cart_lines',
  outcome: 'rejected',
  customerId: 'HOMETOWN',
  reason: 'Change 0: quantity 5000 is over the cap of 500',
  arguments: '{}',
  durationMs: 4,
  replayTaskId: 'over-cap-rejected',
}

function agentRoutes(extra: Record<string, Handler> = {}): Record<string, Handler> {
  const state = { toolsEnabled: true, webMcpEnabled: false }
  return {
    'GET /api/v1/sessions/current': () =>
      json({ user: { email: 'ops@example.test', displayName: 'Northwoods Ops', role: 'ops' } }),
    'GET /api/v1/ops/agent/settings': () => json({ ...state, caps, auditCount: 1 }),
    'PUT /api/v1/ops/agent/settings': async (request) => {
      Object.assign(state, await request.json())
      return json({ ...state, caps, auditCount: 1 })
    },
    'GET /api/v1/agent/status': () =>
      json({ toolsEnabled: state.toolsEnabled, webMcpEnabled: false, replay: { active: false } }),
    'GET /api/v1/ops/agent/replay-tasks': () =>
      json([
        {
          id: 'reorder-swap-double',
          title: 'Reorder, swap trim, double sealant',
          prompt: 'Reorder the last order',
          customerId: 'HOMETOWN',
          steps: 8,
          expectedLines: 3,
        },
      ]),
    'GET /api/v1/ops/agent/tokens': () =>
      json([{ customerId: 'HOMETOWN', customerName: 'Hometown Lumber', token: 'abc123' }]),
    'GET /api/v1/ops/agent/audit': (request) => {
      const outcome = new URL(request.url).searchParams.get('outcome')
      return json(outcome && outcome !== 'rejected' ? [] : [auditRow])
    },
    ...extra,
  }
}

async function agentSection() {
  const heading = await screen.findByRole('heading', { name: 'Agent' })
  expect(heading).toHaveAttribute('id', 'agent-heading')
  return screen.getByRole('region', { name: 'Agent' })
}

describe('Ops console, Agent section', () => {
  it('shows the switches, the caps, the replay tasks, the tokens and the audit rows', async () => {
    stubFetch(agentRoutes())
    renderApp('/ops')
    const section = await agentSection()
    expect(
      await within(section).findByRole('checkbox', { name: /Agent tools enabled/ }),
    ).toBeChecked()
    expect(
      within(section).getByRole('checkbox', { name: /WebMCP tools enabled/ }),
    ).not.toBeChecked()
    expect(within(section).getByText('500')).toBeInTheDocument()
    expect(await within(section).findByText('Reorder, swap trim, double sealant')).toBeVisible()
    expect(within(section).getByRole('button', { name: /^Replay / })).toBeEnabled()
    expect(await within(section).findByText('abc123')).toBeVisible()
    const audit = await within(section).findByRole('table', { name: 'Agent audit' })
    expect(within(audit).getByText('replay')).toBeVisible()
    expect(within(audit).getByText('set_cart_lines')).toBeVisible()
    expect(within(audit).getByText(/over the cap of 500/)).toBeVisible()
  })

  it('saves the kill switch and keeps the saved message after the refetch remounts the form', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let body: unknown
    stubFetch(
      agentRoutes({
        'PUT /api/v1/ops/agent/settings': async (request) => {
          body = await request.json()
          return json({ toolsEnabled: false, webMcpEnabled: false, caps, auditCount: 1 })
        },
      }),
    )
    renderApp('/ops')
    const section = await agentSection()
    await userEvent.click(
      await within(section).findByRole('checkbox', { name: /Agent tools enabled/ }),
    )
    await userEvent.click(within(section).getByRole('button', { name: 'Save' }))
    expect(await within(section).findByText('Agent switches saved.')).toBeVisible()
    expect(body).toEqual({ toolsEnabled: false, webMcpEnabled: false })
    expect(within(section).getByRole('checkbox', { name: /Agent tools enabled/ })).not.toBeChecked()
  })

  it('starts a replay and shows the Api error when one is already running', async () => {
    document.cookie = 'XSRF-TOKEN=tok-ops'
    let started: unknown
    stubFetch(
      agentRoutes({
        'POST /api/v1/ops/agent/replay': async (request) => {
          started = await request.json()
          return json(
            { title: 'Replay already running', status: 409, traceId: 't' },
            409,
            'application/problem+json',
          )
        },
      }),
    )
    renderApp('/ops')
    const section = await agentSection()
    await userEvent.click(await within(section).findByRole('button', { name: /^Replay / }))
    expect(await within(section).findByText(/Replay already running/)).toBeVisible()
    expect(started).toEqual({ taskId: 'reorder-swap-double' })
  })

  it('shows progress and disables Replay while a run is active', async () => {
    stubFetch(
      agentRoutes({
        'GET /api/v1/agent/status': () =>
          json({
            toolsEnabled: true,
            webMcpEnabled: false,
            replay: {
              active: true,
              taskId: 'reorder-swap-double',
              title: 'Reorder',
              step: 2,
              total: 8,
            },
          }),
      }),
    )
    renderApp('/ops')
    const section = await agentSection()
    expect(await within(section).findByText('Replaying Reorder: step 2 of 8')).toBeVisible()
    expect(within(section).getByRole('button', { name: /^Replay / })).toBeDisabled()
  })

  it('copies a dealer token', async () => {
    const user = userEvent.setup()
    stubFetch(agentRoutes())
    renderApp('/ops')
    const section = await agentSection()
    await user.click(
      await within(section).findByRole('button', { name: 'Copy token for Hometown Lumber' }),
    )
    expect(await within(section).findByText('Copied')).toBeVisible()
    expect(await navigator.clipboard.readText()).toBe('abc123')
  })

  it('filters the audit log by outcome', async () => {
    stubFetch(agentRoutes())
    renderApp('/ops')
    const section = await agentSection()
    await within(section).findByRole('table', { name: 'Agent audit' })
    await userEvent.selectOptions(within(section).getByLabelText('Audit outcome'), 'denied')
    await waitFor(() =>
      expect(within(section).getByText('No agent calls match.')).toBeInTheDocument(),
    )
  })
})
