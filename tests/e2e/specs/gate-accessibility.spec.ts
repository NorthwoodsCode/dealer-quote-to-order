import { expect, test, type Page } from '@playwright/test'
import { checkFocus, checkStatic, checkTablet, type FocusTarget } from '../support/a11y'
import { resetDemo } from '../support/api'
import { dropFixture, inbound850Row, openEdiDocuments, priceVariancePo } from '../support/edi'
import { signInAs, users } from '../support/session'
import { addFromProductPage, openConfigurator, sixPanelDoor } from '../support/storefront'

interface PageUnderTest {
  name: string
  open: (page: Page) => Promise<void>
  primary: FocusTarget['primary']
}

const storefrontPages: PageUnderTest[] = [
  {
    name: 'the home page',
    open: async (page) => {
      await page.goto('/')
      await expect(page.getByRole('heading', { name: 'Api health' })).toBeVisible()
      await expect(page.getByRole('heading', { name: 'Demo settings' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Browse products' },
  },
  {
    name: 'the catalog',
    open: async (page) => {
      await page.goto('/products')
      await expect(page.getByRole('link', { name: 'Configure' }).first()).toBeVisible()
      await expect(page.getByText(/\$[\d,]+\.\d{2}/).first()).toBeVisible()
    },
    primary: { role: 'link', name: 'Configure' },
  },
  {
    name: 'a product page',
    open: async (page) => {
      await page.goto(`/products/${sixPanelDoor}`)
      await expect(page.getByRole('heading', { name: 'Price', exact: true })).toBeVisible()
    },
    primary: { role: 'button', name: 'Add to cart' },
  },
  {
    name: 'the configurator',
    open: openConfigurator,
    primary: { role: 'button', name: 'Add to cart' },
  },
  {
    name: 'the cart with one line',
    open: async (page) => {
      await addFromProductPage(page, sixPanelDoor, 1)
      await page.goto('/cart')
      await expect(page.getByRole('heading', { name: 'Checkout' })).toBeVisible()
    },
    primary: { role: 'button', name: 'Place order' },
  },
  {
    name: 'the orders list',
    open: async (page) => {
      await page.goto('/orders')
      await expect(page.getByRole('link', { name: 'W-000990' })).toBeVisible()
    },
    primary: { role: 'link', name: 'W-000990' },
  },
  {
    name: 'the seeded history order',
    open: async (page) => {
      await page.goto('/orders/W-000990')
      await expect(page.getByRole('heading', { name: 'Order W-000990' })).toBeVisible()
      await expect(page.getByRole('heading', { name: 'Timeline' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Keep shopping' },
  },
  {
    name: 'the what-is-real page',
    open: async (page) => {
      await page.goto('/what-is-real')
      await expect(page.getByRole('heading', { name: 'Agent lane' })).toBeVisible()
    },
    primary: { role: 'link', name: 'Products' },
  },
  {
    name: 'the EDI playground notice for a buyer',
    open: async (page) => {
      await page.goto('/edi/playground')
      await expect(page.getByText('The EDI playground needs the ops user.')).toBeVisible()
    },
    primary: { role: 'link', name: 'Sign in as Northwoods Ops.' },
  },
]

const ediPlayground: PageUnderTest = {
  name: 'the EDI playground',
  open: async (page) => {
    await page.goto('/edi/playground')
    await page.getByLabel('Fixture').selectOption({ index: 1 })
    await expect(page.getByRole('button', { name: 'Run' })).toBeEnabled()
    await page.getByRole('button', { name: 'Run' }).click()
    await expect(page.getByRole('heading', { name: 'Envelope validation' })).toBeVisible()
  },
  primary: { role: 'button', name: 'Run' },
}

const signedOutPage: PageUnderTest = {
  name: 'the sign-in page while signed out',
  open: async (page) => {
    await page.goto('/sign-in')
    await expect(page.getByRole('button', { name: /Hometown Buyer/ })).toBeVisible()
  },
  primary: { role: 'button', name: /Hometown Buyer/ },
}

test.beforeEach(async () => {
  await resetDemo()
})

test.describe('storefront pages as a signed-in buyer', () => {
  for (const entry of storefrontPages) {
    test(`${entry.name} passes the accessibility checks and holds at tablet width`, async ({
      page,
    }) => {
      await signInAs(page, users.hometown)
      await entry.open(page)
      expect(await checkStatic(page)).toEqual([])
      expect(await checkFocus(page, { primary: entry.primary }, 80)).toEqual([])
      expect(await checkTablet(page)).toEqual([])
    })
  }
})

test('the sign-in page while signed out passes the accessibility checks and holds at tablet width', async ({
  page,
}) => {
  await signedOutPage.open(page)
  expect(await checkStatic(page)).toEqual([])
  expect(await checkFocus(page, { primary: signedOutPage.primary }, 80)).toEqual([])
  expect(await checkTablet(page)).toEqual([])
})

test.describe('ops pages as Northwoods Ops', () => {
  test('the ops console and its agent section pass the accessibility checks and hold at tablet width', async ({
    page,
  }) => {
    await signInAs(page, users.ops)
    await page.goto('/ops')
    await expect(page.getByRole('heading', { name: 'Integration log' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Chaos controls' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Reset demo' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Audit log' })).toBeVisible()
    expect(await checkStatic(page)).toEqual([])
    expect(
      await checkFocus(page, { primary: { role: 'button', name: 'Reset demo' } }, 120),
    ).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })

  test('the EDI playground with a result passes the accessibility checks and holds at tablet width', async ({
    page,
  }) => {
    await signInAs(page, users.ops)
    await ediPlayground.open(page)
    expect(await checkStatic(page)).toEqual([])
    expect(await checkFocus(page, { primary: ediPlayground.primary }, 80)).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })

  test('the EDI documents page passes the accessibility checks and holds at tablet width', async ({
    page,
  }) => {
    await signInAs(page, users.ops)
    await dropFixture(page, 'price-variance')
    const documents = await openEdiDocuments(page)
    await expect(inbound850Row(documents, priceVariancePo).getByText('Ordered')).toBeVisible({
      timeout: 30_000,
    })
    await expect(page.getByRole('table', { name: 'Variance report' })).toBeVisible()
    expect(await checkStatic(page)).toEqual([])
    expect(
      await checkFocus(page, { primary: { role: 'button', name: 'Drop fixture' } }, 80),
    ).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })

  test('an EDI document page passes the accessibility checks and holds at tablet width', async ({
    page,
  }) => {
    await signInAs(page, users.ops)
    await dropFixture(page, 'price-variance')
    const documents = await openEdiDocuments(page)
    const row = inbound850Row(documents, priceVariancePo)
    await expect(row.getByText('Ordered')).toBeVisible({ timeout: 30_000 })
    await row.getByRole('link', { name: /^Open 850 document/ }).click()
    await expect(page.getByRole('table', { name: 'Mapped lines' })).toBeVisible()
    expect(await checkStatic(page)).toEqual([])
    expect(await checkFocus(page, { primary: { role: 'link', name: /^Order W-/ } }, 80)).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })
})

test.describe('in the dark theme', () => {
  test.use({ colorScheme: 'dark' })

  for (const entry of storefrontPages) {
    test(`${entry.name} passes the accessibility checks and holds at tablet width in dark`, async ({
      page,
    }) => {
      await signInAs(page, users.hometown)
      await entry.open(page)
      await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
      expect(await checkStatic(page)).toEqual([])
      expect(await checkFocus(page, { primary: entry.primary }, 80)).toEqual([])
      expect(await checkTablet(page)).toEqual([])
    })
  }

  test('the sign-in page while signed out passes the accessibility checks in dark', async ({
    page,
  }) => {
    await signedOutPage.open(page)
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
    expect(await checkStatic(page)).toEqual([])
    expect(await checkFocus(page, { primary: signedOutPage.primary }, 80)).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })

  test('the ops console and the EDI playground pass the accessibility checks in dark', async ({
    page,
  }) => {
    await signInAs(page, users.ops)
    await page.goto('/ops')
    await expect(page.getByRole('heading', { name: 'Integration log' })).toBeVisible()
    await expect(page.getByRole('heading', { name: 'Audit log' })).toBeVisible()
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
    expect(await checkStatic(page)).toEqual([])
    expect(
      await checkFocus(page, { primary: { role: 'button', name: 'Reset demo' } }, 120),
    ).toEqual([])
    expect(await checkTablet(page)).toEqual([])

    await ediPlayground.open(page)
    expect(await checkStatic(page)).toEqual([])
    expect(await checkFocus(page, { primary: ediPlayground.primary }, 80)).toEqual([])
    expect(await checkTablet(page)).toEqual([])
  })
})

test.describe('the theme control', () => {
  test.use({ colorScheme: 'light' })

  test('the switch pins dark across a reload and then pins light', async ({ page }) => {
    await page.goto('/')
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

test.describe('the theme control under a dark system scheme', () => {
  test.use({ colorScheme: 'dark' })

  test('the switch starts checked with nothing stored, and its first click pins light', async ({
    page,
  }) => {
    await page.goto('/')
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

test('a buyer completes products to order using only the keyboard', async ({ page }) => {
  await signInAs(page, users.hometown)
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Dealer quote-to-order demo' })).toBeVisible()

  // Tab to the Products link in the main navigation and follow it with Enter.
  await pressTabUntil(
    page,
    page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Products' }),
  )
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/products$/)
  await expect(page.getByRole('heading', { name: 'Products' })).toBeVisible()

  // The product link of the six-panel door opens its product page.
  await pressTabUntil(page, page.getByRole('searchbox', { name: 'Search products' }))
  await page.keyboard.type('Steel Entry Door 36 x 80 Six-Panel')
  const productLink = page.locator(`a[href="/products/${sixPanelDoor}"]`)
  await expect(productLink).toBeVisible()
  await pressTabUntil(page, productLink)
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`/products/${sixPanelDoor}$`))

  // Quantity by typing, then Space on the add to cart button.
  await pressTabUntil(page, page.getByLabel('Quantity'))
  await page.keyboard.press('Control+A')
  await page.keyboard.type('2')
  await expect(page.getByLabel('Quantity')).toHaveValue('2')
  await pressTabUntil(page, page.getByRole('button', { name: 'Add to cart' }))
  await page.keyboard.press('Space')
  await expect(page.getByText('Added to your cart.')).toBeVisible()

  // The Go to cart link in the confirmation, then the checkout form.
  await pressTabUntil(page, page.getByRole('link', { name: 'Go to cart' }))
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\/cart$/)
  await expect(page.getByLabel(/^Quantity for /)).toHaveValue('2')
  await pressTabUntil(page, page.getByLabel('PO number'))
  await page.keyboard.type('PO-KEYBOARD')
  await expect(page.getByLabel('PO number')).toHaveValue('PO-KEYBOARD')
  await pressTabUntil(page, page.getByRole('button', { name: 'Place order' }))
  await page.keyboard.press('Enter')

  // The order carries what was typed: the PO number and the quantity of two.
  await expect(page).toHaveURL(/\/orders\/W-\d+$/)
  await expect(page.getByRole('heading', { name: /^Order W-/ })).toBeVisible()
  await expect(page.getByText('PO-KEYBOARD')).toBeVisible()
  await expect(
    page.getByRole('row', { name: /Six-Panel/ }).getByRole('cell', { name: '2', exact: true }),
  ).toBeVisible()
})

/** Presses Tab until the locator holds the focus; fails after 120 presses. */
async function pressTabUntil(page: Page, target: ReturnType<Page['locator']>): Promise<void> {
  await expect(target).toBeVisible()
  for (let press = 0; press < 120; press += 1) {
    const focused = await target.evaluate((el) => el === document.activeElement)
    if (focused) return
    await page.keyboard.press('Tab')
  }
  throw new Error('the keyboard never reached the expected element')
}
