import { readFileSync } from 'node:fs'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { screens } from '../app/screens'
import { chipFor, findStep, onStep, screenOf, searchFor, tourSteps } from './steps'
import { Tour } from './Tour'
import { TourLink } from './TourLink'

describe('the tour steps', () => {
  it('have unique ids, in a URL-safe form', () => {
    const ids = tourSteps.map((step) => step.id)
    expect(new Set(ids).size).toBe(ids.length)
    for (const id of ids) expect(id).toMatch(/^[a-z][a-z-]*$/)
  })

  it('each sit on a screen the What is real page lists, and carry its preview class', () => {
    for (const step of tourSteps) {
      const screenEntry = screenOf(step)
      expect(screenEntry, step.id).toBeDefined()
      expect(chipFor(step), step.id).toBe(screenEntry!.preview)
      expect(screens.map((entry) => entry.path)).toContain(step.screen)
    }
  })

  it('open at a path that belongs to the step', () => {
    for (const step of tourSteps) {
      expect(onStep(step, step.href), step.id).toBe(true)
      expect(step.targets.length, step.id).toBeGreaterThan(0)
    }
  })

  it('start on the home page and end on What is real', () => {
    expect(tourSteps[0].href).toBe('/')
    expect(tourSteps[tourSteps.length - 1].href).toBe('/what-is-real')
  })

  it('match a path exactly or by segment, never by prefix of a name', () => {
    const order = findStep('order')!
    expect(onStep(order, '/cart')).toBe(true)
    expect(onStep(order, '/orders/P-000001')).toBe(true)
    expect(onStep(order, '/ordersx')).toBe(false)
    const welcome = findStep('welcome')!
    expect(onStep(welcome, '/')).toBe(true)
    expect(onStep(welcome, '/products')).toBe(false)
    expect(findStep('no-such-stop')).toBeUndefined()
  })
})

function Location() {
  const location = useLocation()
  return <div data-testid="location">{location.pathname + location.search}</div>
}

/** The tour inside a router, with a launcher and the given `data-tour` targets on the page. */
function renderTour(initialEntry: string, targets: string[] = []) {
  render(
    <MemoryRouter initialEntries={[initialEntry]}>
      <Routes>
        <Route
          path="*"
          element={
            <>
              <TourLink />
              {targets.map((id) => (
                <div key={id} data-tour={id}>
                  target {id}
                </div>
              ))}
              <Location />
              <Tour />
            </>
          }
        />
      </Routes>
    </MemoryRouter>,
  )
}

const rail = () => screen.findByRole('complementary', { name: 'Guided tour' })

describe('the tour rail', () => {
  afterEach(() => {
    delete document.documentElement.dataset.tourOpen
  })

  it('renders nothing without the parameter or with an unknown stop', async () => {
    renderTour('/')
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
    renderTour('/?tour=no-such-stop')
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
    expect(document.documentElement.dataset.tourOpen).toBeUndefined()
  })

  it('shows the first stop with its counter and chip, spotlights the target and moves on with Next', async () => {
    renderTour('/?tour=welcome', ['hero'])
    const aside = await rail()
    expect(aside).toHaveTextContent('Stop 1 of 8')
    expect(aside).toHaveTextContent('Three minutes, eight stops')
    expect(aside).toHaveTextContent('This screen Simulated')
    expect(screen.getByRole('status')).toHaveTextContent('Stop 1 of 8: Three minutes, eight stops')
    expect(screen.getByText('target hero')).toHaveAttribute('data-tour-active', 'true')
    expect(screen.getByTestId('tour-spotlight')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Back' })).toBeDisabled()
    expect(document.documentElement.dataset.tourOpen).toBe('true')
    expect(
      screen.getByRole('heading', { level: 2, name: 'Three minutes, eight stops' }),
    ).toHaveFocus()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(screen.getByTestId('location')).toHaveTextContent('/sign-in?tour=sign-in')
    expect(aside).toHaveTextContent('Stop 2 of 8')
    expect(screen.getByText('target hero')).not.toHaveAttribute('data-tour-active')

    await userEvent.click(screen.getByRole('button', { name: 'Back' }))
    expect(screen.getByTestId('location')).toHaveTextContent('/?tour=welcome')
  })

  it('shows what to try while the target is not on the page, and no spotlight', async () => {
    renderTour('/configure/entry-door?tour=rules')
    const aside = await rail()
    expect(aside).toHaveTextContent('Stop 5 of 8')
    expect(aside).toHaveTextContent('Try it')
    expect(aside).toHaveTextContent(/Set Fire rating to 20 minute/)
    expect(screen.queryByTestId('tour-spotlight')).toBeNull()
  })

  it('offers to open the page when the viewer is elsewhere, and goes there', async () => {
    renderTour('/products?tour=edi', ['playground'])
    const aside = await rail()
    expect(aside).toHaveTextContent('This stop is on the EDI playground page.')
    expect(screen.queryByRole('button', { name: 'Next' })).toBeNull()
    expect(screen.getByText('target playground')).not.toHaveAttribute('data-tour-active')
    await userEvent.click(screen.getByRole('button', { name: 'Open EDI playground' }))
    expect(screen.getByTestId('location')).toHaveTextContent('/edi/playground?tour=edi')
    expect(screen.getByRole('button', { name: 'Next' })).toBeInTheDocument()
    expect(screen.getByText('target playground')).toHaveAttribute('data-tour-active', 'true')
  })

  it('stays open on the order page after checkout, where the order facts are the target', async () => {
    renderTour('/orders/P-000001?tour=order', ['order'])
    const aside = await rail()
    expect(aside).toHaveTextContent('Stop 6 of 8')
    expect(screen.getByRole('button', { name: 'Next' })).toBeInTheDocument()
    expect(screen.getByText('target order')).toHaveAttribute('data-tour-active', 'true')
  })

  it('closes with Skip, keeping the page and its other parameters', async () => {
    renderTour('/ops/edi?webOrderNumber=P-000001&tour=welcome')
    await rail()
    await userEvent.click(screen.getByRole('button', { name: 'Skip tour' }))
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
    expect(screen.getByTestId('location')).toHaveTextContent('/ops/edi?webOrderNumber=P-000001')
    expect(document.documentElement.dataset.tourOpen).toBeUndefined()
  })

  it('closes with Esc', async () => {
    renderTour('/?tour=welcome')
    await rail()
    await userEvent.keyboard('{Escape}')
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
    expect(screen.getByTestId('location')).toHaveTextContent(/^\/$/)
  })

  it('ends with Finish on the last stop, which has no Skip and no Next', async () => {
    renderTour('/what-is-real?tour=real', ['screens'])
    const aside = await rail()
    expect(aside).toHaveTextContent('Stop 8 of 8')
    expect(screen.queryByRole('button', { name: 'Skip tour' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Next' })).toBeNull()
    await userEvent.click(screen.getByRole('button', { name: 'Finish' }))
    expect(screen.queryByRole('complementary', { name: 'Guided tour' })).toBeNull()
    expect(screen.getByTestId('location')).toHaveTextContent(/^\/what-is-real$/)
  })

  it('moves with the arrow keys while the rail has focus, and returns focus to the launcher on close', async () => {
    renderTour('/?tour=welcome', ['hero'])
    const aside = await rail()
    expect(screen.getByRole('heading', { level: 2 })).toHaveFocus()
    await userEvent.keyboard('{ArrowRight}')
    expect(screen.getByTestId('location')).toHaveTextContent('/sign-in?tour=sign-in')
    await userEvent.keyboard('{ArrowLeft}')
    expect(screen.getByTestId('location')).toHaveTextContent('/?tour=welcome')
    await userEvent.keyboard('{ArrowLeft}')
    expect(screen.getByTestId('location')).toHaveTextContent('/?tour=welcome')
    await userEvent.click(within(aside).getByRole('button', { name: 'Skip tour' }))
    expect(screen.getByRole('link', { name: 'Take the tour' })).toHaveFocus()
  })

  it('lists every stop and jumps to the chosen one', async () => {
    renderTour('/?tour=welcome', ['hero'])
    const aside = await rail()
    const list = within(aside).getByRole('list')
    const links = within(list).getAllByRole('link')
    expect(links.map((link) => link.textContent)).toEqual(tourSteps.map((step) => step.title))
    expect(links[0]).toHaveAttribute('aria-current', 'step')
    await userEvent.click(links[6])
    expect(screen.getByTestId('location')).toHaveTextContent('/edi/playground?tour=edi')
    expect(within(list).getAllByRole('link')[6]).toHaveAttribute('aria-current', 'step')
  })

  it('lets the viewer switch the dimming off and on', async () => {
    renderTour('/?tour=welcome', ['hero'])
    await rail()
    const dim = screen.getByRole('switch', { name: 'Dim the page' })
    expect(dim).toHaveAttribute('aria-checked', 'true')
    expect(screen.getByTestId('tour-spotlight').className).toContain('spotlightDim')
    await userEvent.click(dim)
    expect(dim).toHaveAttribute('aria-checked', 'false')
    expect(screen.getByTestId('tour-spotlight').className).not.toContain('spotlightDim')
  })
})

describe('the docs', () => {
  const NUMBER_WORDS = [
    'zero',
    'one',
    'two',
    'three',
    'four',
    'five',
    'six',
    'seven',
    'eight',
    'nine',
  ]
  const read = (path: string) => readFileSync(new URL(path, import.meta.url), 'utf8')

  it('link the first stop and state the number of stops the manifest has', () => {
    const stops = `${NUMBER_WORDS[tourSteps.length]} stops`
    const readme = read('../../../README.md')
    expect(readme).toContain(`#/${searchFor(tourSteps[0])}`)
    expect(readme).toContain(stops)
    expect(read('../../../docs/DEMO_SCRIPT.md')).toContain(stops)
    expect(read('../../../CHANGELOG.md')).toContain(stops)
    expect(tourSteps[0].title).toContain(stops)
  })
})

describe('TourLink', () => {
  it('points at the first stop', () => {
    render(
      <MemoryRouter>
        <TourLink />
      </MemoryRouter>,
    )
    expect(screen.getByRole('link', { name: 'Take the tour' })).toHaveAttribute(
      'href',
      `/${searchFor(tourSteps[0])}`,
    )
  })
})
