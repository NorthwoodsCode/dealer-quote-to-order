import type { DemoClass } from '../app/demoClass'
import { screens, type Screen } from '../app/screens'

/** The query parameter that carries the id of the open stop; absent, the tour is closed. */
export const TOUR_PARAM = 'tour'

/** One stop of the guided tour. */
export interface TourStep {
  /** Stable id, carried in the URL (`#/configure/entry-door?tour=rules`) so a stop deep-links. */
  id: string
  /** The route pattern of the screen this stop is about, as `screens.ts` lists it; the chip comes from it. */
  screen: string
  /** Where Next, Back and "Open this page" go. */
  href: string
  /** Paths the viewer may be on while this stop is open; elsewhere the rail offers to go back. */
  paths: string[]
  /** `data-tour` ids of the elements this stop points at; the first one on the page gets the spotlight. */
  targets: string[]
  title: string
  /** What the stop shows, in a few sentences. */
  body: string
  /** What the viewer does here; shown when none of the targets is on the page yet. */
  action?: string
}

/**
 * The stops, in order. The viewer does the clicking; the tour points. The wording follows the
 * data rules: every claim says what is Real and what is Simulated, and nothing simulated is
 * described as working.
 */
export const tourSteps: TourStep[] = [
  {
    id: 'welcome',
    screen: '/',
    href: '/',
    paths: ['/'],
    targets: ['hero'],
    title: 'Three minutes, eight stops',
    body: 'This preview runs the storefront entirely in your browser: the same C# configurator rules and X12 parser as the full build, compiled to WebAssembly. The tour points; you click. Each stop carries the label of its screen, Real, Simulated or Concept. Home is Simulated because its health and settings cards stand in for an Api that is not here.',
  },
  {
    id: 'sign-in',
    screen: '/sign-in',
    href: '/sign-in',
    paths: ['/sign-in', '/'],
    targets: ['sign-in', 'session'],
    title: 'Pick a demo buyer',
    body: 'No passwords: the picker stands in for the sign-in of the full build, which issues sessions and per-dealer tokens. The two buyers hold different contracts, so the same door prices differently for each. The rest of the tour assumes Hometown Buyer.',
    action: 'Press Hometown Buyer. You come back to Home signed in; then press Next.',
  },
  {
    id: 'door',
    screen: '/configure/:model',
    href: '/configure/entry-door',
    paths: ['/configure/entry-door'],
    targets: ['options'],
    title: 'The rules run as you click',
    body: 'Every change re-validates the door and derives the unit size, the rough opening and the bill of materials. This is the Domain project compiled to WebAssembly, the same C# the full build runs on the server, held to it by twenty shared configurations in the test suite. The default is a valid 36 by 80 steel door.',
    action: 'Change Height or Glass and watch Sizes and the bill of materials follow.',
  },
  {
    id: 'price',
    screen: '/configure/:model',
    href: '/configure/entry-door',
    paths: ['/configure/entry-door'],
    targets: ['summary'],
    title: 'Priced for this buyer',
    body: "The total is the signed-in buyer's contract price for these options, with the lead time beside it. The pricing rules are real code; the ERP that would supply list prices and availability in the full build is not here, so the price line says simulated and the catalog badges say the same.",
    action: 'Change Height to 96 in and watch the total follow.',
  },
  {
    id: 'rules',
    screen: '/configure/:model',
    href: '/configure/entry-door',
    paths: ['/configure/entry-door'],
    targets: ['violations'],
    title: 'When a rule objects',
    body: 'A fire-rated door needs spring hinges. The rules list the problem, mark both options it names and disable Add to cart until the door is valid again. Fix moves focus to the first option a message names. The messages come from the rule definitions, not from the screen.',
    action: 'Set Fire rating to 20 minute, then choose Spring under Hinges and press Add to cart.',
  },
  {
    id: 'order',
    screen: '/cart',
    href: '/cart',
    paths: ['/cart', '/orders'],
    targets: ['checkout', 'order'],
    title: 'An order that stays in your browser',
    body: "Checkout validates the PO number and, for some customers, a job name, as the full build does. Place order writes the order to this browser's storage and opens it as P-000001. In the full build the order is queued in an outbox and a dispatcher delivers it to the ERP mock, with retries and a dead letter when that fails; none of that runs here, so this screen is Simulated.",
    action:
      'Type a PO number and press Place order. An empty cart? Back one stop and press Add to cart first.',
  },
  {
    id: 'edi',
    screen: '/edi/playground',
    href: '/edi/playground',
    paths: ['/edi/playground'],
    targets: ['mapping', 'playground'],
    title: 'A purchase order through the X12 library',
    body: 'The library validates the envelope, reads the 850, maps each line through the partner profile and the item cross-reference, compares its price with the contract and writes the 997 and 855 it would send. Nothing is stored. The parser and the variance guard are Real; the trading partner and its orders are the simulated part.',
    action: 'Choose the Price variance sample, press Run, then read the Variance column.',
  },
  {
    id: 'real',
    screen: '/what-is-real',
    href: '/what-is-real',
    paths: ['/what-is-real'],
    targets: ['screens'],
    title: 'What is not here',
    body: 'The Api, the ERP mock, the outbox dispatcher, the EDI inbox and the agent lane with its guarded tools and MCP server run only in the full build, on one laptop, from the README. This page lists every screen and every part with its class, so nothing simulated passes for real. That is the end of the tour; the preview stays open.',
  },
]

/** The stop with this id, if any. */
export function findStep(id: string): TourStep | undefined {
  return tourSteps.find((step) => step.id === id)
}

/** The screen a stop is about, from the table the What is real page shows. */
export function screenOf(step: TourStep): Screen | undefined {
  return screens.find((screen) => screen.path === step.screen)
}

/** The class the stop's screen carries in the preview, which is the only build with a tour. */
export function chipFor(step: TourStep): DemoClass {
  return screenOf(step)?.preview ?? 'real'
}

/** True when `pathname` is one of the stop's paths or a sub-path of one (`/orders/P-000001`). */
export function onStep(step: TourStep, pathname: string): boolean {
  return step.paths.some(
    (path) => pathname === path || (path !== '/' && pathname.startsWith(`${path}/`)),
  )
}

/**
 * What an in-app redirect keeps of the current search string so an open tour survives it: the
 * tour's own parameter, or nothing. Sign-in and checkout use it.
 */
export function keepTour(search: string): string {
  const id = new URLSearchParams(search).get(TOUR_PARAM)
  return id === null ? '' : `?${TOUR_PARAM}=${id}`
}

/** The search string that opens a stop, for links and navigation. */
export function searchFor(step: TourStep): string {
  return `?${TOUR_PARAM}=${step.id}`
}
