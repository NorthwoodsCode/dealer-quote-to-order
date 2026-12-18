import { cleanup, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screens } from './screens'
import { PREVIEW_BANNER_TEXT, PreviewBanner } from './PreviewBanner'
import { describeBuild } from './buildInfo'
import { routes, createAppRouter } from './router'
import { simulatedInPreview } from './demoClass'
import { stubFetch, signedOut } from '../test/renderApp'
import { WhatIsRealPage } from '../pages/WhatIsRealPage'
import { MemoryRouter } from 'react-router'

const BANNER =
  'Preview: runs entirely in your browser. ERP, order queue and agent tools are simulated or absent. Full version: see README.'

describe('PreviewBanner', () => {
  it('shows the verbatim text as a status', () => {
    render(<PreviewBanner />)
    expect(PREVIEW_BANNER_TEXT).toBe(BANNER)
    expect(screen.getByRole('status')).toHaveTextContent(BANNER)
  })
})

describe('describeBuild', () => {
  it('shows commit and date, either alone, or Local build', () => {
    expect(describeBuild('abc1234', '2026-12-10')).toBe('Build abc1234 · 2026-12-10')
    expect(describeBuild('abc1234', undefined)).toBe('Build abc1234')
    expect(describeBuild('', '')).toBe('Local build')
    expect(describeBuild(undefined, undefined)).toBe('Local build')
  })
})

describe('simulatedInPreview', () => {
  it('turns real into simulated only in the preview', () => {
    expect(simulatedInPreview('real', true)).toBe('simulated')
    expect(simulatedInPreview('real', false)).toBe('real')
    expect(simulatedInPreview('concept', true)).toBe('concept')
  })
})

describe('router selection', () => {
  afterEach(() => {
    window.history.replaceState({}, '', '/')
  })

  it('reads the location from the hash in preview mode', () => {
    window.history.replaceState({}, '', '/app/#/orders/P-000001')
    const router = createAppRouter(true)
    expect(router.state.location.pathname).toBe('/orders/P-000001')
    router.dispose()
  })

  it('reads the location from the path in full mode', () => {
    window.history.replaceState({}, '', '/products#/orders')
    const router = createAppRouter(false)
    expect(router.state.location.pathname).toBe('/products')
    router.dispose()
  })
})

describe('WhatIsRealPage', () => {
  function renderPage(preview: boolean) {
    render(
      <MemoryRouter>
        <WhatIsRealPage preview={preview} />
      </MemoryRouter>,
    )
  }

  function classOf(name: string): string | null {
    const row = screen
      .getAllByRole('row')
      .find((candidate) => within(candidate).queryAllByRole('cell')[0]?.textContent === name)
    return row ? within(row).getAllByRole('cell')[1].textContent : null
  }

  it('lists every screen with its full-mode class: real, except the quote outcomes concept', () => {
    renderPage(false)
    expect(screen.getByText(/full build/)).toBeInTheDocument()
    for (const screenEntry of screens) {
      expect(classOf(screenEntry.name)).toBe(screenEntry.full === 'concept' ? 'Concept' : 'Real')
    }
    expect(classOf('Quote outcomes')).toBe('Concept')
  })

  it('keeps the quote outcomes screen a concept in preview mode', () => {
    renderPage(true)
    expect(classOf('Quote outcomes')).toBe('Concept')
  })

  it('marks home, sign-in, cart, orders and order as simulated in preview mode', () => {
    renderPage(true)
    expect(screen.getByText(/preview build/)).toBeInTheDocument()
    expect(classOf('Home')).toBe('Simulated')
    expect(classOf('Cart')).toBe('Simulated')
    expect(classOf('Sign in')).toBe('Simulated')
    expect(classOf('Orders')).toBe('Simulated')
    expect(classOf('Order')).toBe('Simulated')
    expect(classOf('Products')).toBe('Real')
  })

  it('lists the EDI lane: the library and the guard as real, the trading partner as simulated', () => {
    renderPage(true)
    const lane = within(screen.getByRole('table', { name: 'EDI lane' }))
    const classOfPart = (text: RegExp) =>
      within(lane.getByRole('row', { name: text })).getAllByRole('cell')[1].textContent
    expect(classOfPart(/X12 parser/)).toBe('Real')
    expect(classOfPart(/partner profiles/)).toBe('Real')
    expect(classOfPart(/variance guard/)).toBe('Real')
    expect(classOfPart(/trading partner and its 850/)).toBe('Simulated')
  })

  it('lists the agent lane: real parts and a simulated model in full, absent in preview', () => {
    renderPage(false)
    const classOfPart = (text: RegExp) =>
      within(
        within(screen.getByRole('table', { name: 'Agent lane' })).getByRole('row', { name: text }),
      ).getAllByRole('cell')[1].textContent
    expect(classOfPart(/Tool layer/)).toBe('Real')
    expect(classOfPart(/MCP server/)).toBe('Real')
    expect(classOfPart(/WebMCP tool registration/)).toBe('Real')
    expect(classOfPart(/Replay runner/)).toBe('Real')
    expect(classOfPart(/The model/)).toBe('Simulated')
    expect(classOfPart(/recorded transcripts/)).toBe('Simulated')
    cleanup()
    renderPage(true)
    expect(classOfPart(/Tool layer/)).toBe('Concept')
  })

  it('marks the EDI playground real and the EDI document screens simulated in preview', () => {
    renderPage(true)
    expect(classOf('EDI playground')).toBe('Real')
    expect(classOf('EDI documents')).toBe('Simulated')
    expect(classOf('EDI document')).toBe('Simulated')
  })

  it('agrees with the classes the routes declare in a full-mode build', () => {
    for (const entry of screens) {
      expect(declaredClass(routes, entry.path), entry.path).toBe(entry.full)
    }
  })
})

function declaredClass(tree: typeof routes, path: string): string | undefined {
  const route = tree[0].children!.find((child) => child.path === path)
  return (route?.handle as { demoClass?: string } | undefined)?.demoClass
}

describe('the app built for preview', () => {
  beforeEach(() => {
    vi.resetModules()
    vi.stubEnv('VITE_BACKEND', 'local')
    vi.stubEnv('VITE_COMMIT', '')
    vi.stubEnv('VITE_BUILD_DATE', '')
    window.localStorage.clear()
  })

  afterEach(() => {
    vi.unstubAllEnvs()
    window.localStorage.clear()
  })

  it('shows the banner, the Local build footer and the what-is-real link, with no network', async () => {
    const fetchMock = stubFetch({ ...signedOut })
    const { renderApp } = await import('../test/renderApp')
    renderApp('/')
    expect(await screen.findByRole('link', { name: 'Sign in as…' })).toBeInTheDocument()
    expect(screen.getByText(BANNER)).toBeInTheDocument()
    expect(screen.getByText('Local build')).toBeInTheDocument()
    expect(
      within(screen.getByRole('navigation', { name: 'Main' })).getByRole('link', {
        name: 'What is real',
      }),
    ).toHaveAttribute('href', '/what-is-real')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('declares the classes the what-is-real table lists for preview', async () => {
    const router = await import('./router')
    const table = await import('./screens')
    for (const entry of table.screens) {
      expect(declaredClass(router.routes, entry.path), entry.path).toBe(entry.preview)
    }
  })

  it('shows the build line when a commit and date are set', async () => {
    vi.stubEnv('VITE_COMMIT', 'abc1234')
    vi.stubEnv('VITE_BUILD_DATE', '2026-12-10')
    stubFetch({})
    const { renderApp } = await import('../test/renderApp')
    renderApp('/')
    expect(await screen.findByText('Build abc1234 · 2026-12-10')).toBeInTheDocument()
  })

  it('offers the tour in the header and the hero, and opens its first stop from the header', async () => {
    const fetchMock = stubFetch({ ...signedOut })
    const { renderApp } = await import('../test/renderApp')
    renderApp('/')
    expect(await screen.findByRole('link', { name: 'Sign in as…' })).toBeInTheDocument()
    const links = screen.getAllByRole('link', { name: 'Take the tour' })
    expect(links).toHaveLength(2)
    for (const link of links) expect(link).toHaveAttribute('href', '/?tour=welcome')
    await userEvent.click(links[0])
    const rail = await screen.findByRole('complementary', { name: 'Guided tour' })
    expect(rail).toHaveTextContent('Stop 1 of 8')
    expect(
      screen.getByRole('heading', { name: 'Dealer quote-to-order demo' }).closest('section'),
    ).toHaveAttribute('data-tour-active', 'true')
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('signs in from the simulated picker and browses the catalog without any request', async () => {
    const fetchMock = stubFetch({})
    const { renderApp } = await import('../test/renderApp')
    renderApp('/sign-in')
    expect(await screen.findByText('Simulated')).toBeInTheDocument()
    await userEvent.click(await screen.findByRole('button', { name: /Hometown Buyer/ }))
    expect(await screen.findByText(/Signed in as Hometown Buyer \(buyer\)/)).toBeInTheDocument()
    expect(window.localStorage.getItem('ndsp.session')).toContain('buyer@hometown.demo')

    await userEvent.click(screen.getByRole('link', { name: 'Products' }))
    expect(await screen.findByRole('heading', { name: 'Products' })).toBeInTheDocument()
    expect(await screen.findAllByRole('heading', { level: 2 })).not.toHaveLength(0)
    expect(fetchMock).not.toHaveBeenCalled()
    expect(window.northwoodsPreview).toBeDefined()
  })
})
