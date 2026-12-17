import { useCallback, useEffect, useLayoutEffect, useRef, useState, type RefObject } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import type { DemoClass } from '../app/demoClass'
import shared from '../components/Shared.module.css'
import { chipFor, onStep, screenOf, searchFor, TOUR_PARAM, tourSteps, type TourStep } from './steps'
import styles from './TourRail.module.css'

const CHIP_LABEL: Record<DemoClass, string> = {
  real: 'Real',
  simulated: 'Simulated',
  concept: 'Concept',
}

const CHIP_CLASS: Record<DemoClass, string> = {
  real: styles.chipReal,
  simulated: styles.chipSimulated,
  concept: styles.chipConcept,
}

/** The ring's distance from the target's box, in px. */
const PADDING = 6

/** The viewport width at and under which the rail becomes a sheet; mirrors TourRail.module.css. */
const SHEET_QUERY = '(max-width: 1024px)'

const NO_TARGETS: string[] = []

interface Box {
  top: number
  left: number
  width: number
  height: number
}

function sameBox(a: Box | null, b: Box | null): boolean {
  if (a === null || b === null) return a === b
  return a.top === b.top && a.left === b.left && a.width === b.width && a.height === b.height
}

function matches(query: string): boolean {
  return typeof window.matchMedia === 'function' && window.matchMedia(query).matches
}

/**
 * Finds the first of the stop's targets on the page, marks it `data-tour-active`, scrolls it into
 * view when it changes and follows its box through scrolling, resizing and re-renders. Returns
 * the box in viewport coordinates, or null while no target is on the page.
 */
function useTarget(targets: string[]): Box | null {
  const [box, setBox] = useState<Box | null>(null)
  useLayoutEffect(() => {
    let frame = 0
    let current: Element | null = null
    let sizes: ResizeObserver | undefined
    const schedule = () => {
      if (!frame) frame = requestAnimationFrame(measure)
    }
    function measure() {
      frame = 0
      let element: Element | null = null
      for (const id of targets) {
        element = document.querySelector(`[data-tour="${id}"]`)
        if (element) break
      }
      if (element !== current) {
        current?.removeAttribute('data-tour-active')
        sizes?.disconnect()
        current = element
        if (element) {
          element.setAttribute('data-tour-active', 'true')
          if (typeof element.scrollIntoView === 'function') {
            element.scrollIntoView({
              block: 'center',
              behavior: matches('(prefers-reduced-motion: reduce)') ? 'auto' : 'smooth',
            })
          }
          if (typeof ResizeObserver !== 'undefined') {
            sizes = new ResizeObserver(schedule)
            sizes.observe(element)
          }
        }
      }
      const rect = element?.getBoundingClientRect()
      const next = rect
        ? { top: rect.top, left: rect.left, width: rect.width, height: rect.height }
        : null
      setBox((previous) => (sameBox(previous, next) ? previous : next))
    }
    measure()
    window.addEventListener('resize', schedule)
    window.addEventListener('scroll', schedule, true)
    // Targets appear after data loads or after the viewer acts (the rule list, the checkout form).
    const changes = new MutationObserver(schedule)
    changes.observe(document.body, { childList: true, subtree: true })
    return () => {
      if (frame) cancelAnimationFrame(frame)
      window.removeEventListener('resize', schedule)
      window.removeEventListener('scroll', schedule, true)
      changes.disconnect()
      sizes?.disconnect()
      current?.removeAttribute('data-tour-active')
    }
  }, [targets])
  return box
}

/**
 * Reports the rail's size to the document as `--tour-inset-right` (the rail) or
 * `--tour-inset-bottom` (the sheet) and marks the document `data-tour-open`, so index.css can keep
 * the page clear of it. Everything is removed when the tour closes.
 */
function useDock(rail: RefObject<HTMLElement | null>) {
  useLayoutEffect(() => {
    const root = document.documentElement
    const element = rail.current
    root.dataset.tourOpen = 'true'
    const apply = () => {
      if (!element) return
      const sheet = matches(SHEET_QUERY)
      const rect = element.getBoundingClientRect()
      root.style.setProperty('--tour-inset-right', sheet ? '0px' : `${rect.width}px`)
      root.style.setProperty('--tour-inset-bottom', sheet ? `${rect.height}px` : '0px')
    }
    apply()
    let sizes: ResizeObserver | undefined
    if (element && typeof ResizeObserver !== 'undefined') {
      sizes = new ResizeObserver(apply)
      sizes.observe(element)
    }
    window.addEventListener('resize', apply)
    return () => {
      sizes?.disconnect()
      window.removeEventListener('resize', apply)
      root.style.removeProperty('--tour-inset-right')
      root.style.removeProperty('--tour-inset-bottom')
      delete root.dataset.tourOpen
    }
  }, [rail])
}

/**
 * The guided tour's rail: the stop's title, its screen's class, what it shows and what the
 * viewer does, with Back, Next (Finish on the last stop), Skip and a switch for the dimming. The
 * viewer clicks the page's own controls; the rail only points, with a spotlight on the stop's
 * target when it is on the page. Esc closes the tour from anywhere.
 */
export default function TourRail({ step }: { step: TourStep }) {
  const navigate = useNavigate()
  const location = useLocation()
  const index = tourSteps.indexOf(step)
  const total = tourSteps.length
  const last = index === total - 1
  const here = onStep(step, location.pathname)
  const box = useTarget(here ? step.targets : NO_TARGETS)
  const [dim, setDim] = useState(true)
  const rail = useRef<HTMLElement>(null)
  const title = useRef<HTMLHeadingElement>(null)
  useDock(rail)

  const go = (target: TourStep) =>
    void navigate({ pathname: target.href, search: searchFor(target) })
  const close = useCallback(() => {
    const params = new URLSearchParams(location.search)
    params.delete(TOUR_PARAM)
    const search = params.toString()
    void navigate({ pathname: location.pathname, search: search ? `?${search}` : '' })
    // The header's launcher stays through the navigation, so focus has somewhere to land.
    document.querySelector<HTMLElement>('[data-tour-launcher]')?.focus()
  }, [location.pathname, location.search, navigate])

  useEffect(() => {
    title.current?.focus({ preventScroll: true })
  }, [])

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !event.defaultPrevented) close()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [close])

  // Arrow keys move between stops only while the rail itself has focus; on the page they belong
  // to the radio groups and selects the viewer is using.
  const onRailKey = (event: React.KeyboardEvent) => {
    if (event.target instanceof HTMLElement && event.target.closest('a, details')) return
    if (event.key === 'ArrowRight' && here && !last) go(tourSteps[index + 1])
    else if (event.key === 'ArrowLeft' && index > 0) go(tourSteps[index - 1])
  }

  const chip = chipFor(step)
  const screenName = screenOf(step)?.name ?? 'next'
  return (
    <>
      {box && (
        <div
          key={step.id}
          className={dim ? `${styles.spotlight} ${styles.spotlightDim}` : styles.spotlight}
          style={{
            top: box.top - PADDING,
            left: box.left - PADDING,
            width: box.width + 2 * PADDING,
            height: box.height + 2 * PADDING,
          }}
          aria-hidden="true"
          data-testid="tour-spotlight"
        />
      )}
      <aside ref={rail} className={styles.rail} aria-label="Guided tour" onKeyDown={onRailKey}>
        <p className={styles.srOnly} role="status">
          {`Stop ${index + 1} of ${total}: ${step.title}`}
        </p>
        <div className={styles.head}>
          <p className={styles.counter} aria-hidden="true">
            Stop {index + 1} of {total}
          </p>
          <p className={styles.chipRow}>
            This screen{' '}
            <span className={`${styles.chip} ${CHIP_CLASS[chip]}`}>{CHIP_LABEL[chip]}</span>
          </p>
        </div>
        <h2 ref={title} tabIndex={-1} className={styles.title}>
          {step.title}
        </h2>
        {here ? (
          <>
            <p className={styles.body}>{step.body}</p>
            {!box && step.action && (
              <p className={styles.action}>
                <strong>Try it</strong>
                {step.action}
              </p>
            )}
          </>
        ) : (
          <p className={styles.elsewhere}>This stop is on the {screenName} page.</p>
        )}
        <div className={styles.controls}>
          <button
            type="button"
            className={styles.secondary}
            disabled={index === 0}
            onClick={() => go(tourSteps[index - 1])}
          >
            Back
          </button>
          {here ? (
            <button
              type="button"
              className={shared.primary}
              onClick={() => (last ? close() : go(tourSteps[index + 1]))}
            >
              {last ? 'Finish' : 'Next'}
            </button>
          ) : (
            <button type="button" className={shared.primary} onClick={() => go(step)}>
              Open {screenName}
            </button>
          )}
          {!last && (
            <button type="button" className={styles.quiet} onClick={close}>
              Skip tour
            </button>
          )}
        </div>
        <button
          type="button"
          role="switch"
          aria-checked={dim}
          className={styles.dim}
          onClick={() => setDim((current) => !current)}
        >
          Dim the page
        </button>
        <details className={styles.stops}>
          <summary>All stops</summary>
          <ol>
            {tourSteps.map((stop) => (
              <li key={stop.id}>
                <Link
                  to={{ pathname: stop.href, search: searchFor(stop) }}
                  aria-current={stop === step ? 'step' : undefined}
                >
                  {stop.title}
                </Link>
              </li>
            ))}
          </ol>
        </details>
      </aside>
    </>
  )
}
