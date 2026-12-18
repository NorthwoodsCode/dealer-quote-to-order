import type { Locator, Page } from '@playwright/test'

/**
 * Automated accessibility checks that need no extra dependency. Each function reads the rendered
 * DOM and returns a list of violation strings, so a spec can `expect(violations).toEqual([])`.
 *
 * What they cover: image alternatives, accessible names of controls, heading structure,
 * landmarks, WCAG 2.x text contrast for solid backgrounds, keyboard focus visibility, and the
 * tablet layout. What they do not cover: screen reader output, focus order beyond the first Tab
 * presses, text on images or gradients, element opacity, hover and active states, zoom and reflow
 * at 400 percent, motion, and content that appears only after an interaction. Lighthouse and a
 * manual pass remain Brandon's (docs/KNOWN_GAPS.md).
 */

/** Tablet viewports the layout is checked at (portrait). */
export const tabletViewports = [
  { width: 820, height: 1180 },
  { width: 768, height: 1024 },
] as const

/** Every `<img>` has alt text, an empty alt, or role="presentation". */
export async function checkImages(page: Page): Promise<string[]> {
  return page.evaluate(() =>
    [...document.querySelectorAll('img')]
      .filter((img) => img.getAttribute('role') !== 'presentation' && !img.hasAttribute('alt'))
      .map((img) => `img without alt: ${img.getAttribute('src') ?? '(no src)'}`),
  )
}

/** Every visible button, link, input, select and textarea has an accessible name. */
export async function checkNames(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const textOf = (el: Element): string => (el as HTMLElement).innerText?.trim() ?? ''
    const byIds = (ids: string): string =>
      ids
        .split(/\s+/)
        .map((id) => document.getElementById(id)?.textContent?.trim() ?? '')
        .join(' ')
        .trim()
    const hasName = (el: Element): boolean => {
      if (byIds(el.getAttribute('aria-labelledby') ?? '')) return true
      if (el.getAttribute('aria-label')?.trim()) return true
      if (el instanceof HTMLInputElement || el instanceof HTMLSelectElement) {
        if ([...(el.labels ?? [])].some((label) => label.textContent?.trim())) return true
      }
      if (el instanceof HTMLTextAreaElement) {
        if ([...(el.labels ?? [])].some((label) => label.textContent?.trim())) return true
      }
      if (el instanceof HTMLInputElement && ['button', 'submit', 'reset'].includes(el.type)) {
        if (el.value.trim()) return true
      }
      if (el.getAttribute('title')?.trim()) return true
      if (textOf(el)) return true
      return [...el.querySelectorAll('img[alt]')].some((img) => img.getAttribute('alt')?.trim())
    }
    const selector =
      'button, a[href], input:not([type="hidden"]), select, textarea, [role="button"]'
    return [...document.querySelectorAll(selector)]
      .filter((el) => el.checkVisibility({ visibilityProperty: true }))
      .filter((el) => !hasName(el))
      .map((el) => `no accessible name: ${el.outerHTML.slice(0, 120)}`)
  })
}

/** One h1, no skipped levels going down, and every aria-labelledby on a section resolves. */
export async function checkHeadings(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const violations: string[] = []
    const headings = [...document.querySelectorAll('h1, h2, h3, h4, h5, h6')].filter((el) =>
      el.checkVisibility({ visibilityProperty: true }),
    )
    const h1Count = headings.filter((el) => el.tagName === 'H1').length
    if (h1Count !== 1) violations.push(`expected one h1, found ${h1Count}`)
    let previous = 0
    for (const heading of headings) {
      const level = Number(heading.tagName.slice(1))
      if (previous > 0 && level > previous + 1) {
        violations.push(
          `heading level skipped: h${previous} then h${level} "${heading.textContent?.trim()}"`,
        )
      }
      previous = level
    }
    for (const section of document.querySelectorAll('section[aria-labelledby]')) {
      const ids = (section.getAttribute('aria-labelledby') ?? '').split(/\s+/)
      for (const id of ids) {
        if (!document.getElementById(id))
          violations.push(`aria-labelledby points at missing id ${id}`)
      }
    }
    return violations
  })
}

/** One main, a named nav, a header, a footer and the demo badge. */
export async function checkLandmarks(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const violations: string[] = []
    const mains = document.querySelectorAll('main').length
    if (mains !== 1) violations.push(`expected one main, found ${mains}`)
    const navs = [...document.querySelectorAll('nav')]
    if (navs.length === 0) violations.push('no nav landmark')
    for (const nav of navs) {
      const named = nav.getAttribute('aria-label')?.trim() || nav.getAttribute('aria-labelledby')
      if (!named) violations.push('nav without a name')
    }
    if (document.querySelectorAll('header').length === 0) violations.push('no header landmark')
    if (document.querySelectorAll('footer').length === 0) violations.push('no footer landmark')
    const badge = document.body.innerText.includes('Demo: fictional company and data')
    if (!badge) violations.push('the demo badge "Demo: fictional company and data" is missing')
    return violations
  })
}

/**
 * WCAG 2.x contrast of visible text against solid backgrounds. The effective background is the
 * first non-transparent ancestor background-color (then the body, then white); translucent
 * foregrounds are composited over it. Disabled controls and text over images or gradients are
 * skipped, as is element opacity (not modelled).
 */
export async function checkContrast(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    type Rgba = { r: number; g: number; b: number; a: number }
    const canvas = document.createElement('canvas')
    canvas.width = 1
    canvas.height = 1
    const context = canvas.getContext('2d', { willReadFrequently: true })
    if (!context) return ['no 2d canvas to parse colors']
    const parse = (value: string): Rgba => {
      context.clearRect(0, 0, 1, 1)
      context.fillStyle = '#000'
      context.fillStyle = value
      context.fillRect(0, 0, 1, 1)
      const [r, g, b, a] = context.getImageData(0, 0, 1, 1).data
      return { r, g, b, a: a / 255 }
    }
    const over = (top: Rgba, bottom: Rgba): Rgba => {
      const a = top.a + bottom.a * (1 - top.a)
      if (a === 0) return { r: 0, g: 0, b: 0, a: 0 }
      const mix = (t: number, b2: number) => (t * top.a + b2 * bottom.a * (1 - top.a)) / a
      return { r: mix(top.r, bottom.r), g: mix(top.g, bottom.g), b: mix(top.b, bottom.b), a }
    }
    const channel = (value: number): number => {
      const s = value / 255
      return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4
    }
    const luminance = (c: Rgba): number =>
      0.2126 * channel(c.r) + 0.7152 * channel(c.g) + 0.0722 * channel(c.b)
    const white: Rgba = { r: 255, g: 255, b: 255, a: 1 }

    /** The solid background behind an element, or null when an image or gradient is in the way. */
    const backgroundOf = (element: Element): Rgba | null => {
      const layers: Rgba[] = []
      for (let node: Element | null = element; node; node = node.parentElement) {
        const style = getComputedStyle(node)
        if (style.backgroundImage !== 'none') return null
        const color = parse(style.backgroundColor)
        if (color.a > 0) {
          layers.push(color)
          if (color.a === 1) break
        }
      }
      return layers.reduceRight((bottom, layer) => over(layer, bottom), white)
    }

    const textSelector =
      'p, a, button, label, td, th, li, span, h1, h2, h3, h4, h5, h6, small, dt, dd, legend, summary, div, strong, em, code, pre'
    const violations: string[] = []
    for (const element of document.querySelectorAll(textSelector)) {
      if (!element.checkVisibility({ visibilityProperty: true })) continue
      const own = [...element.childNodes]
        .filter((node) => node.nodeType === Node.TEXT_NODE)
        .map((node) => node.textContent ?? '')
        .join(' ')
        .trim()
      if (!own) continue
      if (element.closest('option, :disabled, [aria-disabled="true"]')) continue
      const style = getComputedStyle(element)
      const background = backgroundOf(element)
      if (!background) continue
      const foreground = over(parse(style.color), background)
      const light = Math.max(luminance(foreground), luminance(background))
      const dark = Math.min(luminance(foreground), luminance(background))
      const ratio = (light + 0.05) / (dark + 0.05)
      const size = parseFloat(style.fontSize)
      const weight = Number(style.fontWeight)
      const large = size >= 24 || (size >= 18.66 && weight >= 700)
      const required = large ? 3 : 4.5
      if (ratio < required) {
        const hex = (c: Rgba) => `rgb(${Math.round(c.r)}, ${Math.round(c.g)}, ${Math.round(c.b)})`
        violations.push(
          `contrast ${ratio.toFixed(2)} < ${required} on <${element.tagName.toLowerCase()}> ` +
            `"${own.slice(0, 40)}" text ${hex(foreground)} on ${hex(background)}`,
        )
      }
    }
    return violations
  })
}

/** What to reach with the keyboard: a navigation link and the page's primary action. */
export interface FocusTarget {
  /** The role and name of the primary action of the page. */
  primary: { role: 'button' | 'link'; name: string | RegExp }
}

/**
 * Presses Tab `presses` times from the top of the page. Every focused element must be visible and
 * show a focus indicator that the unfocused element does not have (an outline that appears, or a
 * box-shadow that changes), and the sequence must reach the main navigation and the primary action.
 */
export async function checkFocus(page: Page, target: FocusTarget, presses = 40): Promise<string[]> {
  const violations: string[] = []
  // Put the sequential focus starting point at the top of the document, as after a page load.
  await page.evaluate(() => {
    const start = document.createElement('span')
    start.tabIndex = -1
    document.body.prepend(start)
    start.focus()
    start.remove()
    window.scrollTo(0, 0)
  })
  const primary: Locator = page
    .getByRole(target.primary.role, { name: target.primary.name })
    .first()
  let reachedNav = false
  let reachedPrimary = false
  for (let press = 1; press <= presses; press += 1) {
    await page.keyboard.press('Tab')
    const state = await page.evaluate(() => {
      const el = document.activeElement
      if (!el || el === document.body || el === document.documentElement) return null
      const read = () => {
        const style = getComputedStyle(el)
        return {
          outline: style.outlineStyle !== 'none' && parseFloat(style.outlineWidth) > 0,
          shadow: style.boxShadow,
        }
      }
      // Compare the focused styles with the unfocused ones, so a static box-shadow or a permanent
      // outline does not pass as a focus ring. The element is focused again afterwards. A date or
      // time input is a composite control: Tab walks its segments, and blurring and refocusing it
      // would send the caret back to the first segment so Tab would never leave it. Those are read
      // focused only.
      const composite =
        el instanceof HTMLInputElement &&
        ['date', 'datetime-local', 'month', 'time', 'week'].includes(el.type)
      const focused = read()
      let indicator = focused.outline || focused.shadow !== 'none'
      if (!composite) {
        ;(el as HTMLElement).blur()
        const blurred = read()
        ;(el as HTMLElement).focus()
        indicator =
          (focused.outline && !blurred.outline) ||
          (focused.shadow !== 'none' && focused.shadow !== blurred.shadow)
      }
      return {
        label: `${el.tagName.toLowerCase()} "${((el as HTMLElement).innerText ?? '').trim().slice(0, 30)}"`,
        visible: el.checkVisibility({ visibilityProperty: true }),
        indicator,
        refocused: document.activeElement === el,
        inNav: Boolean(el.closest('nav[aria-label="Main"]')),
      }
    })
    if (!state) break
    if (!state.visible)
      violations.push(`Tab ${press}: focused element is not visible: ${state.label}`)
    if (!state.indicator) violations.push(`Tab ${press}: no focus indicator on ${state.label}`)
    if (!state.refocused)
      violations.push(`Tab ${press}: the element lost focus when it was re-focused: ${state.label}`)
    if (state.inNav) reachedNav = true
    if (
      !reachedPrimary &&
      (await primary.count()) > 0 &&
      (await primary.evaluate((el) => el === document.activeElement))
    ) {
      reachedPrimary = true
    }
    if (reachedNav && reachedPrimary) break
  }
  if (!reachedNav) violations.push(`the main navigation was not reached in ${presses} Tab presses`)
  if (!reachedPrimary) {
    violations.push(
      `the primary action ${target.primary.role} "${String(target.primary.name)}" was not reached in ${presses} Tab presses`,
    )
  }
  return violations
}

/**
 * At each tablet width: no horizontal overflow, the main navigation and its links visible, and
 * every button, text input and select at least 44px tall. Radio buttons and checkboxes are
 * exempt, as in web/src/index.css. The original viewport is restored afterwards.
 */
export async function checkTablet(page: Page): Promise<string[]> {
  const original = page.viewportSize()
  const violations: string[] = []
  for (const viewport of tabletViewports) {
    await page.setViewportSize(viewport)
    const found = await page.evaluate(() => {
      const problems: string[] = []
      const root = document.documentElement
      if (root.scrollWidth > root.clientWidth + 1) {
        problems.push(`horizontal overflow: scrollWidth ${root.scrollWidth} > ${root.clientWidth}`)
      }
      const nav = document.querySelector('nav[aria-label="Main"]')
      if (!nav || !nav.checkVisibility({ visibilityProperty: true })) {
        problems.push('the main navigation is not visible')
      } else {
        for (const link of nav.querySelectorAll('a')) {
          const box = link.getBoundingClientRect()
          if (box.width === 0 || box.height === 0 || box.right > root.clientWidth + 1) {
            problems.push(`nav link outside the viewport: "${link.textContent?.trim()}"`)
          }
        }
      }
      const controls = document.querySelectorAll(
        'button, select, textarea, input:not([type="hidden"]):not([type="radio"]):not([type="checkbox"])',
      )
      for (const control of controls) {
        if (!control.checkVisibility({ visibilityProperty: true })) continue
        const height = control.getBoundingClientRect().height
        if (height < 44) {
          problems.push(`control ${Math.round(height)}px tall: ${control.outerHTML.slice(0, 80)}`)
        }
      }
      return problems
    })
    for (const problem of found) violations.push(`${viewport.width}x${viewport.height}: ${problem}`)
  }
  if (original) await page.setViewportSize(original)
  return violations
}

/** Runs images, names, headings, landmarks and contrast, prefixing each violation with its check. */
export async function checkStatic(page: Page): Promise<string[]> {
  const checks: [string, () => Promise<string[]>][] = [
    ['images', () => checkImages(page)],
    ['names', () => checkNames(page)],
    ['headings', () => checkHeadings(page)],
    ['landmarks', () => checkLandmarks(page)],
    ['contrast', () => checkContrast(page)],
  ]
  const violations: string[] = []
  for (const [name, run] of checks) {
    for (const violation of await run()) violations.push(`${name}: ${violation}`)
  }
  return violations
}
