import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Provider } from 'react-redux'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { makeStore } from '../app/store'
import { documentSummary, ediRoutes, fixture, reconciliation, reconciliationRow } from '../test/edi'
import { json, renderApp, signedOut, stubFetch, type Handler } from '../test/renderApp'
import { OpsEdiPage } from './OpsEdiPage'

const varianceRow = {
  partnerId: 'BIGBOX',
  poNumber: '4500012348',
  webOrderNumber: 'W-000001',
  receivedAt: '2026-12-10T09:30:00Z',
  lineNumber: '1',
  buyerPartNumber: 'BB-1',
  productId: 'LAP-8-PINE',
  qty: 60,
  uom: 'EA',
  poUnitPrice: 15.64,
  contractUnitPrice: 14.7,
  variancePercent: 6.39,
  dollarImpact: 56.4,
  action: 'accept-at-contract',
  withinTolerance: false,
  partnerRunningImpact: 56.4,
  partnerTotalImpact: 146.3,
}

function routes(extra: Record<string, Handler> = {}): Record<string, Handler> {
  return {
    ...ediRoutes,
    'GET /api/v1/ops/edi/documents': () =>
      json([
        documentSummary(),
        documentSummary({
          id: 5,
          type: '997',
          status: 'Sent',
          direction: 'outbound',
          hasVariance: false,
          summary: 'A',
          poNumber: undefined,
          webOrderNumber: undefined,
        }),
      ]),
    'GET /api/v1/ops/edi/variance-report': () =>
      json([
        varianceRow,
        { ...varianceRow, lineNumber: '2', dollarImpact: -9.9, partnerRunningImpact: 46.5 },
      ]),
    'GET /api/v1/ops/edi/reconciliation': () => json(reconciliation),
    ...extra,
  }
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('OpsEdiPage', () => {
  it('lists documents with links to the detail and the order', async () => {
    stubFetch(routes())
    renderApp('/ops/edi')
    const table = await screen.findByRole('table', { name: 'EDI documents' })
    expect(within(table).getByRole('link', { name: 'Open 850 document 4' })).toHaveAttribute(
      'href',
      '/ops/edi/4',
    )
    expect(within(table).getByRole('link', { name: 'W-000001' })).toHaveAttribute(
      'href',
      '/orders/W-000001',
    )
    expect(within(table).getByText('Ordered')).toBeInTheDocument()
    expect(within(table).getByText(/3 lines, 2 price changed/)).toBeInTheDocument()
    expect(within(table).getByText(/price variance/)).toBeInTheDocument()
    expect(within(table).getByRole('link', { name: 'Open 997 document 5' })).toBeInTheDocument()
  })

  it('sends the filters it was given and says when nothing matches', async () => {
    const queries: string[] = []
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/documents': (request) => {
          queries.push(new URL(request.url).search)
          return json([])
        },
      }),
    )
    renderApp('/ops/edi?webOrderNumber=W-000001')
    expect(await screen.findByText('No EDI documents match.')).toBeInTheDocument()
    const form = screen.getByRole('form', { name: 'Document filter' })
    await within(form).findByRole('option', { name: 'BIGBOX' })
    await userEvent.selectOptions(within(form).getByLabelText('Partner'), 'BIGBOX')
    await userEvent.selectOptions(within(form).getByLabelText('Direction'), 'outbound')
    await userEvent.selectOptions(within(form).getByLabelText('Type'), '855')
    await userEvent.selectOptions(within(form).getByLabelText('Status'), 'Sent')
    await waitFor(() =>
      expect(queries.at(-1)).toBe(
        '?partnerId=BIGBOX&direction=outbound&type=855&status=Sent&webOrderNumber=W-000001',
      ),
    )
    expect(queries[0]).toBe('?webOrderNumber=W-000001')
    expect(within(form).getByRole('link', { name: 'show all' })).toHaveAttribute('href', '/ops/edi')
  })

  it('ignores an order filter that is not a web order number', async () => {
    const queries: string[] = []
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/documents': (request) => {
          queries.push(new URL(request.url).search)
          return json([])
        },
      }),
    )
    renderApp('/ops/edi?webOrderNumber=nope')
    await screen.findByText('No EDI documents match.')
    expect(queries).toEqual([''])
  })

  it('drops a fixture into the inbox and reports the file name', async () => {
    const drops: { url: string; body: unknown }[] = []
    stubFetch(
      routes({
        'POST /api/v1/ops/edi/inbox/BIGBOX': async (request) => {
          drops.push({ url: new URL(request.url).pathname, body: await request.json() })
          return json(
            { partnerId: 'BIGBOX', fileName: '20261210-093000-price-variance.850.edi' },
            202,
          )
        },
      }),
    )
    renderApp('/ops/edi')
    const form = await screen.findByRole('form', { name: 'Drop a fixture' })
    await within(form).findByRole('option', { name: 'price-variance' })
    await userEvent.selectOptions(within(form).getByLabelText('Fixture'), fixture.name)
    await userEvent.click(within(form).getByRole('button', { name: 'Drop fixture' }))
    expect(
      await screen.findByText(/Dropped 20261210-093000-price-variance.850.edi/),
    ).toBeInTheDocument()
    expect(drops).toEqual([
      { url: '/api/v1/ops/edi/inbox/BIGBOX', body: { fixture: 'price-variance' } },
    ])
  })

  it('shows the problem when the drop fails', async () => {
    stubFetch(
      routes({
        'POST /api/v1/ops/edi/inbox/BIGBOX': () =>
          json(
            { title: 'Not found', status: 404, detail: "No fixture 'clean'.", traceId: 't3' },
            404,
            'application/problem+json',
          ),
      }),
    )
    renderApp('/ops/edi')
    const form = await screen.findByRole('form', { name: 'Drop a fixture' })
    await within(form).findByRole('option', { name: 'clean' })
    await userEvent.click(within(form).getByRole('button', { name: 'Drop fixture' }))
    expect(await screen.findByText(/Not found: No fixture 'clean'/)).toBeInTheDocument()
  })

  it('shows the variance report with signed impacts and the partner total', async () => {
    stubFetch(routes())
    renderApp('/ops/edi')
    const report = await screen.findByRole('table', { name: 'Variance report' })
    expect(
      within(report).getByText('+$56.40', { selector: 'td:nth-of-type(11)' }),
    ).toBeInTheDocument()
    expect(within(report).getByText('-$9.90')).toBeInTheDocument()
    expect(within(report).getAllByText('+6.39%')).toHaveLength(2)
    expect(within(report).getAllByText('accept-at-contract')).toHaveLength(2)
    expect(screen.getByText('+$146.30')).toBeInTheDocument()
    expect(screen.getByText(/Total impact for BIGBOX/)).toBeInTheDocument()
  })

  it('says so when there is no variance and shows a problem from the report', async () => {
    stubFetch(routes({ 'GET /api/v1/ops/edi/variance-report': () => json([]) }))
    renderApp('/ops/edi')
    expect(await screen.findByText(/No PO line has been priced away/)).toBeInTheDocument()
  })

  it('shows the report problem as an alert', async () => {
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/variance-report': () =>
          json(
            {
              title: 'Internal error',
              status: 500,
              detail: 'the report query is not written yet',
              traceId: 't4',
            },
            500,
            'application/problem+json',
          ),
      }),
    )
    renderApp('/ops/edi')
    expect(await screen.findByText(/the report query is not written yet/)).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'EDI documents' })).toBeInTheDocument()
  })

  it('compares the acknowledged price with the invoiced one and can keep only the differences', async () => {
    stubFetch(routes())
    renderApp('/ops/edi')
    const section = await screen.findByRole('region', { name: 'Acknowledged against invoiced' })
    expect(
      await within(section).findByText(
        'BIGBOX: +$9.90 net on 3 invoiced lines (1 differing, absolute $9.90), 0 pending',
      ),
    ).toBeInTheDocument()
    const table = within(section).getByRole('table', { name: 'Reconciliation' })
    expect(within(table).getAllByRole('row')).toHaveLength(4)
    const posts = within(table)
      .getAllByRole('row')
      .find((row) => within(row).queryByText('CORNER-POST-OS'))
    expect(posts).toBeDefined()
    expect(within(posts!).getAllByText('$19.80')).toHaveLength(2)
    expect(within(posts!).getAllByText('$19.47')).toHaveLength(2)
    expect(within(posts!).getByText('+$9.90')).toBeInTheDocument()
    expect(within(posts!).getByText('differs')).toBeInTheDocument()
    expect(within(posts!).getByText('IN000001')).toBeInTheDocument()
    const orderLinks = within(table).getAllByRole('link', { name: 'W-000001' })
    expect(orderLinks).toHaveLength(3)
    expect(orderLinks[0]).toHaveAttribute('href', '/orders/W-000001')

    await userEvent.click(within(section).getByLabelText('Only differences'))
    expect(within(table).getAllByRole('row')).toHaveLength(2)
    expect(within(table).queryByText('LAP-8-PINE')).not.toBeInTheDocument()
  })

  it('names the pending lines instead of calling them clean when only differences are shown', async () => {
    const pendingRow = (lineNumber: string) =>
      reconciliationRow({
        lineNumber,
        comparison: 'pending',
        invoicedUnitPrice: undefined,
        delta: undefined,
        invoiceNumber: undefined,
        orderStatus: 'Submitted',
      })
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/reconciliation': () =>
          json({
            partners: [
              {
                ...reconciliation.partners[0],
                compared: 0,
                differing: 0,
                pending: 3,
                net: 0,
                absolute: 0,
              },
            ],
            rows: [pendingRow('1'), pendingRow('2'), pendingRow('3')],
          }),
      }),
    )
    renderApp('/ops/edi')
    const section = await screen.findByRole('region', { name: 'Acknowledged against invoiced' })
    expect(
      await within(section).findByText(
        'BIGBOX: $0.00 net on 0 invoiced lines (0 differing, absolute $0.00), 3 pending',
      ),
    ).toBeInTheDocument()
    expect(within(section).getAllByRole('row')).toHaveLength(4)
    await userEvent.click(within(section).getByLabelText('Only differences'))
    expect(await within(section).findByText('Not compared yet: 3 pending.')).toBeInTheDocument()
    expect(within(section).queryByRole('table')).not.toBeInTheDocument()
  })

  it('says when every line matches once filtered and when there is nothing to compare', async () => {
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/reconciliation': () =>
          json({
            partners: [{ ...reconciliation.partners[0], differing: 0, net: 0, absolute: 0 }],
            rows: [reconciliationRow()],
          }),
      }),
    )
    renderApp('/ops/edi')
    const section = await screen.findByRole('region', { name: 'Acknowledged against invoiced' })
    expect(
      await within(section).findByText(
        'BIGBOX: $0.00 net on 3 invoiced lines (0 differing, absolute $0.00), 0 pending',
      ),
    ).toBeInTheDocument()
    await userEvent.click(within(section).getByLabelText('Only differences'))
    expect(
      await within(section).findByText('Every invoiced line carries its acknowledged price.'),
    ).toBeInTheDocument()
    expect(within(section).queryByRole('table')).not.toBeInTheDocument()

    vi.restoreAllMocks()
    stubFetch(
      routes({ 'GET /api/v1/ops/edi/reconciliation': () => json({ partners: [], rows: [] }) }),
    )
    renderApp('/ops/edi')
    expect(await screen.findByText('No EDI order to compare yet.')).toBeInTheDocument()
  })

  it('counts pending, ambiguous and unmatched lines beside the net', async () => {
    stubFetch(
      routes({
        'GET /api/v1/ops/edi/reconciliation': () =>
          json({
            partners: [
              {
                ...reconciliation.partners[0],
                compared: 1,
                differing: 0,
                pending: 2,
                ambiguous: 1,
                unmatched: 1,
                net: 0,
                absolute: 0,
              },
            ],
            rows: [
              reconciliationRow({
                comparison: 'pending',
                invoicedUnitPrice: undefined,
                delta: undefined,
                invoiceNumber: undefined,
                orderStatus: 'Submitted',
              }),
            ],
          }),
      }),
    )
    renderApp('/ops/edi')
    const section = await screen.findByRole('region', { name: 'Acknowledged against invoiced' })
    expect(
      await within(section).findByText(
        'BIGBOX: $0.00 net on 1 invoiced line (0 differing, absolute $0.00), 2 pending, 1 ambiguous, 1 unmatched',
      ),
    ).toBeInTheDocument()
    expect(await within(section).findByText('pending')).toBeInTheDocument()
    expect(await within(section).findByText('Submitted')).toBeInTheDocument()
  })

  it('asks for the ops user in the full version', async () => {
    stubFetch({ ...signedOut })
    renderApp('/ops/edi')
    expect(await screen.findByText(/The EDI documents needs the ops user/)).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'EDI documents' })).not.toBeInTheDocument()
  })

  it('shows one notice and makes no request in the preview', () => {
    const fetchMock = stubFetch({})
    render(
      <Provider store={makeStore()}>
        <MemoryRouter>
          <OpsEdiPage preview />
        </MemoryRouter>
      </Provider>,
    )
    expect(screen.getByText(/need the full version/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'EDI playground' })).toHaveAttribute(
      'href',
      '/edi/playground',
    )
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
