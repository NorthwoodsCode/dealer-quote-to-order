import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { Provider } from 'react-redux'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { makeStore } from '../app/store'
import { cleanFixture, ediRoutes, fixture, playgroundResult } from '../test/edi'
import { json, renderApp, signedOut, stubFetch } from '../test/renderApp'
import { EdiPlaygroundPage } from './EdiPlaygroundPage'

afterEach(() => {
  vi.restoreAllMocks()
})

describe('EdiPlaygroundPage', () => {
  it('fills the editor from a fixture, runs it and shows every part of the result', async () => {
    const seen: unknown[] = []
    stubFetch({
      ...ediRoutes,
      'POST /api/v1/edi/playground': async (request) => {
        seen.push(await request.json())
        return json(playgroundResult)
      },
    })
    renderApp('/edi/playground')
    expect(await screen.findByRole('heading', { name: 'EDI playground' })).toBeInTheDocument()
    expect(
      screen.getByText(/stores nothing, creates no order and skips the duplicate PO check/),
    ).toBeInTheDocument()

    await screen.findByRole('option', { name: fixture.title })
    await userEvent.selectOptions(screen.getByLabelText('Fixture'), 'price-variance')
    expect(screen.getByLabelText('850 content')).toHaveValue(fixture.content)
    await userEvent.click(screen.getByRole('button', { name: 'Run' }))

    expect(await screen.findByRole('heading', { name: 'Envelope validation' })).toBeInTheDocument()
    expect(seen).toEqual([{ partnerId: 'BIGBOX', content: fixture.content }])
    expect(screen.getByText('accepted')).toBeInTheDocument()
    expect(screen.getByText('4500012348')).toBeInTheDocument()

    const mapped = screen.getByRole('table', { name: 'Mapped lines' })
    expect(within(mapped).getByText('price-changed (IP)')).toBeInTheDocument()
    expect(within(mapped).getByText('+6.39%')).toBeInTheDocument()
    expect(within(mapped).getByText('+$56.40')).toBeInTheDocument()
    expect(
      within(mapped).getByText('$14.70', { selector: 'td:nth-of-type(7)' }),
    ).toBeInTheDocument()

    expect(screen.getByLabelText('997 text')).toHaveTextContent('ST*997*0001~')
    expect(screen.getByLabelText('855 text')).toHaveTextContent('ST*855*0001~')
    const segments = screen.getByRole('table', { name: 'Segments' })
    expect(within(segments).getByText('ISA')).toBeInTheDocument()
    expect(within(segments).getByText('00 | BIGBOXDEMO')).toBeInTheDocument()
  })

  it('keeps Run disabled until there is content, then shows a rejected envelope with no 855', async () => {
    stubFetch({
      ...ediRoutes,
      'POST /api/v1/edi/playground': () =>
        json({
          partnerId: 'BIGBOX',
          segments: [],
          envelope: {
            status: 'rejected',
            errors: [{ code: 'READER', message: 'The text is not an X12 interchange.' }],
          },
        }),
    })
    renderApp('/edi/playground')
    const run = await screen.findByRole('button', { name: 'Run' })
    expect(run).toBeDisabled()
    await userEvent.type(screen.getByLabelText('850 content'), 'garbage')
    expect(run).toBeEnabled()
    await userEvent.click(run)

    expect(await screen.findByText('The text is not an X12 interchange.')).toBeInTheDocument()
    expect(screen.getByText('rejected')).toBeInTheDocument()
    expect(screen.getByText('No segments could be read.')).toBeInTheDocument()
    expect(screen.getByText('No 850 was read.')).toBeInTheDocument()
    expect(screen.getByText(/Nothing was mapped/)).toBeInTheDocument()
    expect(screen.getByText(/No 997: the interchange header could not be read/)).toBeInTheDocument()
    expect(screen.getByText(/No 855: the envelope was not accepted/)).toBeInTheDocument()
  })

  it('shows a held mapping, the ship-to error and a problem from the run', async () => {
    let calls = 0
    stubFetch({
      ...ediRoutes,
      'POST /api/v1/edi/playground': () => {
        calls += 1
        return calls === 1
          ? json({
              ...playgroundResult,
              mapping: {
                ...playgroundResult.mapping,
                hold: true,
                shipToError: 'unknown ship-to 9999',
              },
              ack855: undefined,
            })
          : json(
              {
                title: 'Unknown partner',
                status: 404,
                detail: 'No trading partner.',
                traceId: 't1',
              },
              404,
              'application/problem+json',
            )
      },
    })
    renderApp('/edi/playground')
    await screen.findByRole('option', { name: 'Clean order' })
    await userEvent.selectOptions(screen.getByLabelText('Fixture'), 'clean')
    await userEvent.click(screen.getByRole('button', { name: 'Run' }))
    expect(await screen.findByText('unknown ship-to 9999')).toBeInTheDocument()
    expect(screen.getByText(/holds this order for review/)).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Run' }))
    expect(await screen.findByText(/Unknown partner: No trading partner/)).toBeInTheDocument()
  })

  it('says so when there are no partner profiles and shows load problems', async () => {
    stubFetch({
      ...ediRoutes,
      'GET /api/v1/edi/partners': () => json([]),
      'GET /api/v1/edi/fixtures': () =>
        json({ title: 'Forbidden', status: 403, traceId: 't2' }, 403, 'application/problem+json'),
    })
    renderApp('/edi/playground')
    expect(await screen.findByText('No trading partner profiles were found.')).toBeInTheDocument()
    expect(await screen.findByText(/Forbidden/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Run' })).toBeDisabled()
  })

  it('offers only the fixtures of the chosen partner', async () => {
    stubFetch({
      ...ediRoutes,
      'GET /api/v1/edi/partners': () =>
        json([ediRoutesPartner('BIGBOX'), ediRoutesPartner('LAKEPART')]),
      'GET /api/v1/edi/fixtures': () => json([cleanFixture, { ...fixture, partnerId: 'LAKEPART' }]),
    })
    renderApp('/edi/playground')
    await screen.findByRole('option', { name: 'Clean order' })
    const fixtureSelect = screen.getByLabelText('Fixture')
    expect(
      within(fixtureSelect)
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual(['Choose a sample 850', 'Clean order'])
    await userEvent.selectOptions(screen.getByLabelText('Partner'), 'LAKEPART')
    await screen.findByRole('option', { name: fixture.title })
    expect(
      within(screen.getByLabelText('Fixture'))
        .getAllByRole('option')
        .map((o) => o.textContent),
    ).toEqual(['Choose a sample 850', fixture.title])
  })

  it('asks for the ops user in the full version', async () => {
    stubFetch({ ...signedOut })
    renderApp('/edi/playground')
    expect(await screen.findByText(/The EDI playground needs the ops user/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Run' })).not.toBeInTheDocument()
  })

  it('needs no session in the preview', async () => {
    stubFetch({
      'GET /api/v1/edi/partners': ediRoutes['GET /api/v1/edi/partners'],
      'GET /api/v1/edi/fixtures': ediRoutes['GET /api/v1/edi/fixtures'],
    })
    render(
      <Provider store={makeStore()}>
        <MemoryRouter>
          <EdiPlaygroundPage preview />
        </MemoryRouter>
      </Provider>,
    )
    expect(await screen.findByLabelText('Fixture')).toBeInTheDocument()
    expect(screen.queryByText(/needs the ops user/)).not.toBeInTheDocument()
  })
})

function ediRoutesPartner(id: string) {
  return {
    id,
    name: `${id} Partner`,
    customerId: id,
    version: '004010',
    interchangeQualifier: 'ZZ',
    interchangeId: id,
    priceTolerancePercent: 2,
    priceVarianceAction: 'hold',
    gs1CompanyPrefix: '9999990',
  }
}
