import { expect, test, type Page } from '@playwright/test'
import { checkStatic, checkTablet } from '../support/a11y'
import { bannerText, openRoute, signInAsHometown } from './support'

const rail = (page: Page) => page.getByRole('complementary', { name: 'Guided tour' })
const active = (page: Page) => page.locator('[data-tour-active="true"]')
const next = (page: Page) => rail(page).getByRole('button', { name: 'Next' }).click()

test('the tour walks its eight stops on one origin, and the rules load only when the configurator opens', async ({
  page,
}, testInfo) => {
  test.slow()
  const origin = new URL(testInfo.project.use.baseURL ?? '').origin
  const foreign: string[] = []
  const framework: string[] = []
  page.on('request', (request) => {
    const url = request.url()
    if (new URL(url).origin !== origin) foreign.push(url)
    if (url.includes('/_framework/')) framework.push(url)
  })

  // Stop 1: home. The header link starts the tour; the hero is the target.
  await openRoute(page, '/')
  await page.getByRole('link', { name: 'Take the tour' }).first().click()
  await expect(page).toHaveURL(/#\/\?tour=welcome$/)
  await expect(rail(page)).toContainText('Stop 1 of 8')
  await expect(rail(page)).toContainText('This screen Simulated')
  await expect(active(page)).toContainText('Dealer quote-to-order demo')
  await expect(page.getByTestId('tour-spotlight')).toBeVisible()
  await expect(rail(page).getByRole('button', { name: 'Back' })).toBeDisabled()
  await expect(page.getByText(bannerText)).toBeVisible()

  // Stop 2: sign in. The picker is the target; after signing in, the session line is.
  await next(page)
  await expect(page).toHaveURL(/#\/sign-in\?tour=sign-in$/)
  await expect(rail(page)).toContainText('Stop 2 of 8')
  await expect(active(page).getByRole('button', { name: /Hometown Buyer/ })).toBeVisible()
  await page.getByRole('button', { name: /Hometown Buyer/ }).click()
  await expect(page).toHaveURL(/#\/\?tour=sign-in$/)
  await expect(active(page)).toContainText('Signed in as Hometown Buyer')
  await expect(rail(page)).toContainText('Stop 2 of 8')
  await page.waitForLoadState('networkidle')
  expect(framework).toEqual([])

  // Stop 3: the configurator, whose rules are the first thing that needs the runtime.
  await next(page)
  await expect(page).toHaveURL(/#\/configure\/entry-door\?tour=door$/)
  await expect(rail(page)).toContainText('Stop 3 of 8')
  await expect(rail(page)).toContainText('This screen Real')
  await expect(page.getByRole('heading', { name: /^Price/ })).toBeVisible({ timeout: 60_000 })
  await expect(active(page).getByRole('radiogroup', { name: 'Material' })).toBeVisible()
  expect(framework).not.toEqual([])

  // Stop 4: the total follows an option.
  await next(page)
  await expect(rail(page)).toContainText('Stop 4 of 8')
  const total = page.getByTestId('summary-total')
  await expect(active(page).getByTestId('summary-total')).toBeVisible()
  const before = await total.innerText()
  await page.getByRole('radiogroup', { name: 'Height' }).getByLabel('96 in').check()
  await expect(total).not.toHaveText(before)

  // Stop 5: a rule objects. The target appears when it does; Fix lands on the first option named.
  await next(page)
  await expect(rail(page)).toContainText('Stop 5 of 8')
  await expect(rail(page)).toContainText('Try it')
  await expect(page.getByTestId('tour-spotlight')).toHaveCount(0)
  await page.getByRole('radiogroup', { name: 'Fire rating' }).getByLabel('20 minute').check()
  const alert = page.getByRole('alert')
  await expect(alert).toContainText('spring hinges')
  await expect(alert).toHaveAttribute('data-tour-active', 'true')
  await expect(rail(page)).not.toContainText('Try it')
  await alert.getByRole('button', { name: /^Fix/ }).first().click()
  await expect(
    page.getByRole('radiogroup', { name: 'Fire rating' }).getByLabel('20 minute'),
  ).toBeFocused()
  await page.getByRole('radiogroup', { name: 'Hinges' }).getByLabel('Spring').check()
  await expect(page.getByRole('alert')).toHaveCount(0)
  await expect(rail(page)).toContainText('Try it')
  const addToCart = page.getByRole('button', { name: 'Add to cart' })
  await expect(addToCart).toBeEnabled()
  await addToCart.click()
  await expect(page.getByText('Added to your cart.')).toBeVisible()

  // Stop 6: the order. Checkout is the target; after Place order, the order's facts are.
  await next(page)
  await expect(page).toHaveURL(/#\/cart\?tour=order$/)
  await expect(rail(page)).toContainText('Stop 6 of 8')
  await expect(rail(page)).toContainText('This screen Simulated')
  await expect(active(page).getByRole('button', { name: 'Place order' })).toBeVisible()
  await page.getByLabel('PO number').fill('PO-TOUR')
  await page.getByRole('button', { name: 'Place order' }).click()
  await expect(page).toHaveURL(/#\/orders\/P-000001\?tour=order$/)
  await expect(page.getByRole('heading', { name: 'Order P-000001' })).toBeVisible()
  await expect(rail(page)).toContainText('Stop 6 of 8')
  await expect(active(page)).toContainText('PO-TOUR')
  await expect(page.getByText('Simulated').first()).toBeVisible()

  // Stop 7: the EDI playground. The form is the target; after Run, the mapping is.
  await next(page)
  await expect(page).toHaveURL(/#\/edi\/playground\?tour=edi$/)
  await expect(rail(page)).toContainText('Stop 7 of 8')
  await expect(rail(page)).toContainText('This screen Real')
  await expect(active(page).getByRole('button', { name: 'Run' })).toBeVisible()
  await page.getByLabel('Fixture').selectOption('price-variance')
  await page.getByRole('button', { name: 'Run' }).click()
  await expect(page.getByRole('heading', { name: 'Mapping' })).toBeVisible({ timeout: 60_000 })
  await expect(active(page).getByRole('heading', { name: 'Mapping' })).toBeVisible()
  await expect(active(page)).toContainText('Variance')

  // Stop 8: what is real. Finish closes the tour and leaves the viewer on the page.
  await next(page)
  await expect(page).toHaveURL(/#\/what-is-real\?tour=real$/)
  await expect(rail(page)).toContainText('Stop 8 of 8')
  await expect(active(page).getByRole('cell', { name: 'EDI playground' })).toBeVisible()
  await expect(rail(page).getByRole('button', { name: 'Skip tour' })).toHaveCount(0)
  await rail(page).getByRole('button', { name: 'Finish' }).click()
  await expect(rail(page)).toHaveCount(0)
  await expect(page).toHaveURL(/#\/what-is-real$/)
  await expect(page.getByRole('heading', { name: 'What is real' })).toBeVisible()
  await expect(page.getByTestId('tour-spotlight')).toHaveCount(0)

  expect(foreign).toEqual([])
})

test('a stop opened from elsewhere offers its page, Back and Skip work, and the page keeps its parameters', async ({
  page,
}) => {
  await openRoute(page, '/ops/edi?webOrderNumber=P-000001&tour=edi')
  await expect(rail(page)).toContainText('This stop is on the EDI playground page.')
  await expect(rail(page).getByRole('button', { name: 'Next' })).toHaveCount(0)
  await rail(page).getByRole('button', { name: 'Open EDI playground' }).click()
  await expect(page).toHaveURL(/#\/edi\/playground\?tour=edi$/)
  await expect(rail(page)).toContainText('Stop 7 of 8')
  await rail(page).getByRole('button', { name: 'Back' }).click()
  await expect(page).toHaveURL(/#\/cart\?tour=order$/)
  await openRoute(page, '/ops/edi?webOrderNumber=P-000001&tour=edi')
  await rail(page).getByRole('button', { name: 'Skip tour' }).click()
  await expect(rail(page)).toHaveCount(0)
  await expect(page).toHaveURL(/#\/ops\/edi\?webOrderNumber=P-000001$/)
})

test.describe('with reduced motion', () => {
  test.use({ reducedMotion: 'reduce' })

  test('a deep link opens a stop mid-tour, the spotlight holds still, and Esc closes it', async ({
    page,
  }) => {
    await signInAsHometown(page)
    await openRoute(page, '/configure/entry-door?tour=door')
    await expect(rail(page)).toContainText('Stop 3 of 8')
    const spotlight = page.getByTestId('tour-spotlight')
    await expect(spotlight).toBeVisible()
    expect(await spotlight.evaluate((el) => getComputedStyle(el).animationName)).toBe('none')
    expect(await spotlight.evaluate((el) => getComputedStyle(el).transitionDuration)).toBe('0s')
    // The rail's title took focus, so the arrow keys move between stops.
    await expect(rail(page).getByRole('heading', { level: 2 })).toBeFocused()
    await page.keyboard.press('ArrowRight')
    await expect(page).toHaveURL(/#\/configure\/entry-door\?tour=price$/)
    await page.keyboard.press('ArrowLeft')
    await expect(page).toHaveURL(/#\/configure\/entry-door\?tour=door$/)
    await page.keyboard.press('Escape')
    await expect(rail(page)).toHaveCount(0)
    await expect(page).toHaveURL(/#\/configure\/entry-door$/)
    await expect(spotlight).toHaveCount(0)
    await expect(page.getByRole('link', { name: 'Take the tour' }).first()).toBeFocused()
  })
})

for (const scheme of ['light', 'dark'] as const) {
  test.describe(`in the ${scheme} theme`, () => {
    test.use({ colorScheme: scheme })

    test('the open rail passes the accessibility checks and keeps the page clear of itself at tablet widths', async ({
      page,
    }) => {
      await signInAsHometown(page)
      await openRoute(page, '/configure/entry-door?tour=rules')
      await expect(rail(page)).toContainText('Try it')
      await expect(page.locator('html')).toHaveAttribute('data-theme', scheme)
      expect(await checkStatic(page)).toEqual([])
      expect(await checkTablet(page)).toEqual([])

      // Under 1025 px the rail is a sheet that reports its height; the body is padded by it and
      // the configurator's sticky summary bar sits above it, so no control is under the sheet.
      await page.setViewportSize({ width: 768, height: 1024 })
      await expect
        .poll(() =>
          page.evaluate(() =>
            parseFloat(
              getComputedStyle(document.documentElement).getPropertyValue('--tour-inset-bottom'),
            ),
          ),
        )
        .toBeGreaterThan(0)
      const railTop = await rail(page).evaluate((el) => el.getBoundingClientRect().top)
      const summary = page.getByRole('region', { name: 'Order summary' })
      await summary.getByRole('button', { name: 'Add to cart' }).scrollIntoViewIfNeeded()
      const summaryBottom = await summary.evaluate((el) => el.getBoundingClientRect().bottom)
      expect(summaryBottom).toBeLessThanOrEqual(railTop + 1)
      const bodyPadding = await page.evaluate(() =>
        parseFloat(getComputedStyle(document.body).paddingBottom),
      )
      expect(bodyPadding).toBeGreaterThan(0)
    })
  })
}
