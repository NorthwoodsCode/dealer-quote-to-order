import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { addDays, assessNeedBy, needByMessage, todayIso } from '../lib/needBy'
import { cartLine, signedInRoutes } from '../test/fixtures'
import { json, renderApp, signedOut, stubFetch, type Handler } from '../test/renderApp'

const schema = {
  model: 'entry-door',
  name: 'Entry Door System',
  baseProductId: 'ENTRY-DOOR-SYS',
  options: [
    {
      id: 'material',
      label: 'Material',
      defaultValue: 'steel',
      values: [
        { value: 'steel', label: 'Steel' },
        { value: 'fiberglass', label: 'Fiberglass' },
      ],
    },
    {
      id: 'slabWidth',
      label: 'Slab width',
      defaultValue: '36',
      values: [
        { value: '36', label: '36 in' },
        { value: '30', label: '30 in' },
        { value: '32', label: '32 in' },
        { value: '34', label: '34 in' },
      ],
    },
    {
      id: 'fireRating',
      label: 'Fire rating',
      defaultValue: 'none',
      values: [
        { value: 'none', label: 'None' },
        { value: '20min', label: '20 minutes' },
      ],
    },
    {
      id: 'finish',
      label: 'Finish',
      defaultValue: 'primed',
      values: [
        { value: 'primed', label: 'Primed' },
        { value: 'stained', label: 'Stained' },
      ],
    },
  ],
  rules: [],
  constants: {},
}

const goodResult = {
  model: 'entry-door',
  valid: true,
  violations: [],
  derived: {
    unitLabel: '36 x 80 steel, right-hand inswing',
    unitWidthIn: '38',
    unitHeightIn: '82.25',
    roughOpeningWidthIn: '38.5',
    roughOpeningHeightIn: '82.75',
    slabSku: 'SLAB-ST-36-80',
  },
  bom: [{ sku: 'SLAB-ST-36-80', description: 'Steel slab', qty: 1 }],
  leadTimeDays: 10,
  price: {
    base: 600,
    adders: [{ ruleId: 'AD-WIDTH', label: 'Slab width 36 in', amount: 25 }],
    contractAdjustment: -60,
    total: 565,
    currency: 'USD',
    source: 'live',
    asOf: '2026-12-01T12:00:00Z',
  },
}

const badResult = {
  ...goodResult,
  valid: false,
  violations: [
    {
      ruleId: 'RQ-FIRE-STEEL',
      message: 'A 20-minute fire rating requires a steel slab.',
      optionIds: ['fireRating', 'material'],
    },
  ],
  price: undefined,
}

function routes(
  validate: Handler,
  extra: Record<string, Handler> = {},
  session: Record<string, Handler> = signedInRoutes,
) {
  return {
    ...session,
    'GET /api/v1/configurator/entry-door/schema': () => json(schema),
    'POST /api/v1/configurator/entry-door/validate': validate,
    ...extra,
  }
}

describe('ConfiguratorPage', () => {
  afterEach(() => {
    window.sessionStorage.clear()
  })

  it('checks a need-by date against the lead time and remembers it for the cart', async () => {
    stubFetch(routes(() => json(goodResult)))
    renderApp('/configure/entry-door')
    const field = await screen.findByLabelText('Needed on site')
    expect(screen.getByText(/Enter the date the job needs it/)).toBeInTheDocument()
    expect(field).toHaveAttribute('min', todayIso())

    const comfortable = addDays(todayIso(), 30)
    fireEvent.change(field, { target: { value: comfortable } })
    expect(
      screen.getByText(needByMessage(assessNeedBy(todayIso(), 10, comfortable), 10)),
    ).toBeInTheDocument()
    expect(screen.getByText(/20 days to spare\.$/)).toBeInTheDocument()

    const tooSoon = addDays(todayIso(), 3)
    fireEvent.change(field, { target: { value: tooSoon } })
    expect(screen.getByText(/7 days after your need-by date\.$/)).toBeInTheDocument()
    expect(window.sessionStorage.getItem('northwoods-need-by')).toBe(tooSoon)
    expect(screen.getByText(/^Simulated: calendar days from today/)).toBeInTheDocument()
  })

  it('renders the schema with defaults, validates, and shows the price breakdown', async () => {
    const bodies: unknown[] = []
    stubFetch(
      routes(async (request) => {
        bodies.push(await request.json())
        return json(goodResult)
      }),
    )
    renderApp('/configure/entry-door')
    expect(await screen.findByRole('radiogroup', { name: 'Material' })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'Steel' })).toBeChecked()
    expect(screen.getByRole('combobox', { name: 'Slab width' })).toHaveValue('36')
    expect(await screen.findByText('36 x 80 steel, right-hand inswing')).toBeInTheDocument()
    expect(screen.getByText('38.5 in')).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Steel slab' })).toBeInTheDocument()
    expect(screen.getByText('10 days')).toBeInTheDocument()
    expect(screen.getByText('Base list price')).toBeInTheDocument()
    expect(screen.getByText('Slab width 36 in')).toBeInTheDocument()
    expect(screen.getByText('-$60.00')).toBeInTheDocument()
    expect(screen.getByText('$565.00')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add to cart' })).toBeEnabled()
    expect(bodies[0]).toEqual({
      selections: { material: 'steel', slabWidth: '36', fireRating: 'none', finish: 'primed' },
    })
  })

  it('posts validate on change and marks the options of a violation', async () => {
    const bodies: { selections: Record<string, string> }[] = []
    stubFetch(
      routes(async (request) => {
        const body = (await request.json()) as { selections: Record<string, string> }
        bodies.push(body)
        return json(body.selections.fireRating === '20min' ? badResult : goodResult)
      }),
    )
    renderApp('/configure/entry-door')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('radio', { name: '20 minutes' }))
    const alert = await screen.findByRole('alert')
    expect(within(alert).getByText('A 20-minute fire rating requires a steel slab.')).toBeVisible()
    expect(screen.getByRole('radiogroup', { name: 'Fire rating' })).toHaveAttribute(
      'aria-invalid',
      'true',
    )
    expect(screen.getByRole('radiogroup', { name: 'Material' })).toHaveAttribute(
      'aria-invalid',
      'true',
    )
    expect(screen.getByRole('radiogroup', { name: 'Finish' })).toHaveAttribute(
      'aria-invalid',
      'false',
    )
    expect(bodies.at(-1)?.selections.fireRating).toBe('20min')
    expect(screen.getByRole('button', { name: 'Add to cart' })).toBeDisabled()
    expect(screen.getByText(/Fix the problems listed above/)).toBeInTheDocument()
  })

  it('adds the configured unit to the cart', async () => {
    let body: unknown
    stubFetch(
      routes(() => json(goodResult), {
        'POST /api/v1/carts/current/cartlines': async (request) => {
          body = await request.json()
          return json(cartLine, 201)
        },
      }),
    )
    renderApp('/configure/entry-door')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('radio', { name: 'Fiberglass' }))
    const button = screen.getByRole('button', { name: 'Add to cart' })
    expect(button).toBeDisabled()
    await waitFor(() => expect(button).toBeEnabled())
    await user.click(button)
    expect(await screen.findByRole('link', { name: 'Go to cart' })).toBeInTheDocument()
    expect(body).toEqual({
      productId: 'ENTRY-DOOR-SYS',
      uom: 'EA',
      qty: 1,
      configuration: {
        model: 'entry-door',
        selections: {
          material: 'fiberglass',
          slabWidth: '36',
          fireRating: 'none',
          finish: 'primed',
        },
      },
    })
  })

  it('disables add to cart with a reason when signed out', async () => {
    stubFetch(routes(() => json({ ...goodResult, price: undefined }), {}, signedOut))
    renderApp('/configure/entry-door')
    expect(await screen.findByText('36 x 80 steel, right-hand inswing')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add to cart' })).toBeDisabled()
    expect(await screen.findByText(/Sign in to add to cart/)).toBeInTheDocument()
    expect(screen.queryByText('Base list price')).not.toBeInTheDocument()
  })

  it('moves focus to the offending control from a violation Fix button', async () => {
    stubFetch(
      routes(async (request) => {
        const body = (await request.json()) as { selections: Record<string, string> }
        return json(body.selections.fireRating === '20min' ? badResult : goodResult)
      }),
    )
    renderApp('/configure/entry-door')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('radio', { name: '20 minutes' }))
    await user.click(
      await screen.findByRole('button', {
        name: 'Fix: A 20-minute fire rating requires a steel slab',
      }),
    )
    expect(screen.getByRole('radio', { name: '20 minutes' })).toHaveFocus()
  })

  it('shows the same total in the summary card and keeps the sizes and BOM tables open', async () => {
    stubFetch(routes(() => json(goodResult)))
    renderApp('/configure/entry-door')
    expect(await screen.findByTestId('summary-total')).toHaveTextContent('Total $565.00')
    expect(screen.getByRole('heading', { name: 'Sizes' }).closest('details')).toHaveAttribute(
      'open',
    )
    expect(
      screen.getByRole('heading', { name: 'Bill of materials' }).closest('details'),
    ).toHaveAttribute('open')
  })

  it('names the part in the exploded view when a BOM row takes focus', async () => {
    stubFetch(routes(() => json(goodResult)))
    renderApp('/configure/entry-door')
    const user = userEvent.setup()
    await user.click(await screen.findByRole('button', { name: 'SLAB-ST-36-80' }))
    expect(screen.getByText('Part: SLAB-ST-36-80')).toBeInTheDocument()
    expect(screen.getByTestId('exploded-part-SLAB-ST-36-80')).toHaveAttribute('data-active', 'true')
    await user.tab()
    expect(screen.getByText(/Hover or focus a bill of materials row/)).toBeInTheDocument()
    const row = screen.getByRole('row', { name: /^SLAB-ST-36-80/ })
    await user.hover(row)
    expect(screen.getByText('Part: SLAB-ST-36-80')).toBeInTheDocument()
    await user.unhover(row)
    expect(screen.queryByText('Part: SLAB-ST-36-80')).not.toBeInTheDocument()
  })
})
