import { render, screen, within } from '@testing-library/react'
import { Provider } from 'react-redux'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { makeStore } from '../app/store'
import { documentSummary, ediRoutes, envelope, mapping, purchaseOrder, segments } from '../test/edi'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'
import { OpsEdiDocumentPage } from './OpsEdiDocumentPage'

const detail = {
  ...documentSummary(),
  raw: 'ISA*00*RAW~\nST*850*0001~\n',
  segments,
  envelope,
  document: purchaseOrder,
  mapping,
  errors: ['ERP unavailable'],
  related: [
    documentSummary({ id: 5, type: '997', direction: 'outbound', status: 'Sent', summary: 'A' }),
    documentSummary({
      id: 6,
      type: '855',
      direction: 'outbound',
      status: 'Sent',
      summary: undefined,
    }),
  ],
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('OpsEdiDocumentPage', () => {
  it('shows the raw text and the parsed segments side by side with the rest of the detail', async () => {
    stubFetch({ ...ediRoutes, 'GET /api/v1/ops/edi/documents/4': () => json(detail) })
    renderApp('/ops/edi/4')
    expect(await screen.findByRole('heading', { name: 'EDI document 4' })).toBeInTheDocument()
    const raw = await screen.findByLabelText('Raw document')
    expect(raw).toHaveTextContent('ISA*00*RAW~')
    expect(screen.getByRole('table', { name: 'Segments' })).toBeInTheDocument()
    expect(raw.closest('section')?.parentElement).toBe(
      screen.getByRole('table', { name: 'Segments' }).closest('section')?.parentElement,
    )
    expect(screen.getByRole('link', { name: 'Order W-000001' })).toHaveAttribute(
      'href',
      '/orders/W-000001',
    )
    expect(screen.getByRole('heading', { name: 'Envelope validation' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Purchase order' })).toBeInTheDocument()
    const mapped = screen.getByRole('table', { name: 'Mapped lines' })
    expect(within(mapped).getByText('price-changed (IP)')).toBeInTheDocument()
    expect(screen.getByText('ERP unavailable')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'outbound 997 5' })).toHaveAttribute(
      'href',
      '/ops/edi/5',
    )
    expect(screen.getByRole('link', { name: 'outbound 855 6' })).toHaveAttribute(
      'href',
      '/ops/edi/6',
    )
    expect(screen.getByRole('link', { name: 'Back to the EDI documents' })).toHaveAttribute(
      'href',
      '/ops/edi',
    )
  })

  it('shows an outbound document without a mapping and with no related documents', async () => {
    stubFetch({
      ...ediRoutes,
      'GET /api/v1/ops/edi/documents/5': () =>
        json({
          ...documentSummary({
            id: 5,
            type: '997',
            direction: 'outbound',
            status: 'Sent',
            webOrderNumber: undefined,
            summary: undefined,
          }),
          raw: 'ST*997~',
          segments: [],
          related: [],
        }),
    })
    renderApp('/ops/edi/5')
    expect(await screen.findByLabelText('Raw document')).toHaveTextContent('ST*997~')
    expect(screen.getByText('No related documents.')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Mapping' })).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Errors' })).not.toBeInTheDocument()
    expect(screen.getByText('No segments could be read.')).toBeInTheDocument()
  })

  it('shows the 404 problem and rejects a malformed id without a request', async () => {
    const fetchMock = stubFetch({
      ...ediRoutes,
      'GET /api/v1/ops/edi/documents/99': () =>
        json(
          { title: 'Not found', status: 404, detail: 'No document 99.', traceId: 't5' },
          404,
          'application/problem+json',
        ),
    })
    renderApp('/ops/edi/99')
    expect(await screen.findByText(/Not found: No document 99/)).toBeInTheDocument()

    fetchMock.mockClear()
    renderApp('/ops/edi/abc')
    expect(
      await screen.findByText('The document id must be a positive whole number.'),
    ).toBeInTheDocument()
    expect(
      fetchMock.mock.calls.some(([input]) =>
        String((input as Request).url).includes('documents/abc'),
      ),
    ).toBe(false)
  })

  it('asks for the ops user in the full version', async () => {
    stubFetch({ ...signedOut })
    renderApp('/ops/edi/4')
    expect(await screen.findByText(/needs the ops user/)).toBeInTheDocument()
  })

  it('shows the notice in the preview', () => {
    const fetchMock = stubFetch({})
    render(
      <Provider store={makeStore()}>
        <MemoryRouter initialEntries={['/ops/edi/4']}>
          <OpsEdiDocumentPage preview />
        </MemoryRouter>
      </Provider>,
    )
    expect(screen.getByText(/need the full version/)).toBeInTheDocument()
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
