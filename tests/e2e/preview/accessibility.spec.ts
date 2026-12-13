import { expect, test, type Page } from '@playwright/test'
import { checkFocus, checkStatic, checkTablet, type FocusTarget } from '../support/a11y'
import { openRoute, placeConfiguredOrder, signInAsHometown } from './support'

interface PageUnderTest {
  name: string
  open: (page: Page) => Promise<void>
  primary: FocusTarget['primary']
}

const pages: PageUnderTest[] = [
  {
    name: 'the home page',
    open: async (page) => {
      await openRoute(page, '/')
      await expect(page.getByRole('heading', { name: 'Dealer quote-to-order demo' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Browse products' },
  },
  {
    name: 'the catalog',
    open: async (page) => {
      await openRoute(page, '/products')
      await expect(page.getByRole('link', { name: 'Configure' }).first()).toBeVisible()
      await expect(page.getByText(/\$[\d,]+\.\d{2}/).first()).toBeVisible()
    },
    primary: { role: 'link', name: 'Configure' },
  },
  {
    name: 'a product page',
    open: async (page) => {
      await openRoute(page, '/products/DR-ST-36-80-6P')
      await expect(page.getByRole('heading', { name: 'Price', exact: true })).toBeVisible()
    },
    primary: { role: 'button', name: 'Add to cart' },
  },
  {
    name: 'the configurator',
    open: async (page) => {
      await openRoute(page, '/configure/entry-door')
      await expect(page.getByRole('heading', { name: /^Price/ })).toBeVisible()
      await expect(page.getByRole('button', { name: 'Add to cart' })).toBeEnabled()
    },
    primary: { role: 'button', name: 'Add to cart' },
  },
  {
    name: 'the cart with one line',
    open: async (page) => {
      await openRoute(page, '/configure/entry-door')
      const addToCart = page.getByRole('button', { name: 'Add to cart' })
      await expect(addToCart).toBeEnabled()
      await addToCart.click()
      await expect(page.getByText('Added to your cart.')).toBeVisible()
      await openRoute(page, '/cart')
      await expect(page.getByRole('heading', { name: 'Checkout' })).toBeVisible()
    },
    primary: { role: 'button', name: 'Place order' },
  },
  {
    name: 'the orders list',
    open: async (page) => {
      await openRoute(page, '/orders')
      await expect(page.getByRole('heading', { name: 'Your orders' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
  {
    name: 'the ops console',
    open: async (page) => {
      await openRoute(page, '/ops')
      await expect(page.getByRole('heading', { name: 'Ops console' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
  {
    name: 'the EDI documents page',
    open: async (page) => {
      await openRoute(page, '/ops/edi')
      await expect(page.getByRole('heading', { name: 'EDI documents' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
  {
    name: 'the EDI playground with a result',
    open: async (page) => {
      await openRoute(page, '/edi/playground')
      await page.getByLabel('Fixture').selectOption('clean')
      await page.getByRole('button', { name: 'Run' }).click()
      await expect(page.getByRole('heading', { name: 'Envelope validation' })).toBeVisible({
        timeout: 60_000,
      })
    },
    primary: { role: 'button', name: 'Run' },
  },
  {
    name: 'the what-is-real page',
    open: async (page) => {
      await openRoute(page, '/what-is-real')
      await expect(page.getByRole('heading', { name: 'Agent lane' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
  {
    name: 'a page that does not exist',
    open: async (page) => {
      await openRoute(page, '/no-such-page')
      await expect(page.getByRole('main')).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
]

test.describe('preview pages as a signed-in buyer', () => {
  for (const entry of pages) {
    test(`${entry.name} passes the accessibility checks and holds at tablet width`, async ({
      page,
    }) => {
      await signInAsHometown(page)
      await entry.open(page)
      expect(await checkStatic(page)).toEqual([])
      expect(await checkFocus(page, { primary: entry.primary }, 80)).toEqual([])
      expect(await checkTablet(page)).toEqual([])
    })
  }
})

test.describe('preview pages in the dark theme', () => {
  test.use({ colorScheme: 'dark' })

  for (const entry of pages) {
    test(`${entry.name} passes the accessibility checks and holds at tablet width in dark`, async ({
      page,
    }) => {
      await signInAsHometown(page)
      await entry.open(page)
      await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
      expect(await checkStatic(page)).toEqual([])
      expect(await checkFocus(page, { primary: entry.primary }, 80)).toEqual([])
      expect(await checkTablet(page)).toEqual([])
    })
  }
})

test.describe('the theme control in the preview', () => {
  test.use({ colorScheme: 'light' })

  test('the switch pins dark across a reload and then pins light', async ({ page }) => {
    await openRoute(page, '/')
    const html = page.locator('html')
    const toggle = page.getByRole('switch', { name: 'Dark theme' })
    await expect(html).toHaveAttribute('data-theme', 'light')
    await expect(toggle).not.toBeChecked()
    await toggle.click()
    await expect(html).toHaveAttribute('data-theme', 'dark')
    await expect(toggle).toBeChecked()
    await page.reload()
    await expect(html).toHaveAttribute('data-theme', 'dark')
    await expect(toggle).toBeChecked()
    await toggle.click()
    await expect(html).toHaveAttribute('data-theme', 'light')
    expect(await page.evaluate(() => localStorage.getItem('northwoods-theme'))).toBe('light')
  })
})

test.describe('the theme control under a dark system scheme in the preview', () => {
  test.use({ colorScheme: 'dark' })

  test('the switch starts checked with nothing stored, and its first click pins light', async ({
    page,
  }) => {
    await openRoute(page, '/')
    const html = page.locator('html')
    const toggle = page.getByRole('switch', { name: 'Dark theme' })
    await expect(html).toHaveAttribute('data-theme', 'dark')
    await expect(toggle).toBeChecked()
    expect(await page.evaluate(() => localStorage.getItem('northwoods-theme'))).toBeNull()
    await toggle.click()
    await expect(html).toHaveAttribute('data-theme', 'light')
    await expect(toggle).not.toBeChecked()
    expect(await page.evaluate(() => localStorage.getItem('northwoods-theme'))).toBe('light')
  })
})

test('the sign-in page while signed out passes the accessibility checks and holds at tablet width', async ({
  page,
}) => {
  await openRoute(page, '/sign-in')
  await expect(page.getByRole('button', { name: /Hometown Buyer/ })).toBeVisible()
  expect(await checkStatic(page)).toEqual([])
  expect(
    await checkFocus(page, { primary: { role: 'button', name: /Hometown Buyer/ } }, 80),
  ).toEqual([])
  expect(await checkTablet(page)).toEqual([])
})

test('the order page and the orders list with an order pass the accessibility checks and hold at tablet width', async ({
  page,
}) => {
  await placeConfiguredOrder(page, 'PO-A11Y')
  expect(await checkStatic(page)).toEqual([])
  expect(await checkFocus(page, { primary: { role: 'link', name: 'Keep shopping' } }, 80)).toEqual(
    [],
  )
  expect(await checkTablet(page)).toEqual([])

  await openRoute(page, '/orders')
  await expect(page.getByRole('link', { name: 'P-000001' })).toBeVisible()
  expect(await checkStatic(page)).toEqual([])
  expect(await checkFocus(page, { primary: { role: 'link', name: 'P-000001' } }, 80)).toEqual([])
  expect(await checkTablet(page)).toEqual([])
})
