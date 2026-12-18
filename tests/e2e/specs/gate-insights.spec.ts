import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { choose, openConfigurator } from '../support/storefront'

function plusDays(days: number): string {
  const date = new Date()
  date.setDate(date.getDate() + days)
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}

test.beforeEach(async ({ page }) => {
  await resetDemo()
  await signInAs(page, users.hometown)
})

test('a need-by date is checked against the lead time on the configurator and carried to the cart', async ({
  page,
}) => {
  await openConfigurator(page)
  const summary = page.getByRole('region', { name: 'Order summary' })
  await expect(summary.getByText('Lead time: 10 days')).toBeVisible()
  await summary.getByLabel('Needed on site').fill(plusDays(12))
  await expect(summary.getByRole('status')).toHaveText(/\(10-day lead time\), 2 days to spare\.$/)

  await choose(page, 'Material', 'Steel')
  await choose(page, 'Hinges', 'Spring')
  await choose(page, 'Fire rating', '20 minute')
  await expect(summary.getByText('Lead time: 17 days')).toBeVisible()
  await expect(summary.getByRole('status')).toHaveText(
    /\(17-day lead time\), 5 days after your need-by date\.$/,
  )
  await expect(summary.getByText(/^Simulated: calendar days from today/)).toBeVisible()

  await page.getByRole('button', { name: 'Add to cart' }).click()
  await page.getByRole('link', { name: 'Go to cart' }).click()
  const delivery = page.getByRole('region', { name: 'Delivery' })
  await expect(
    delivery.getByText(/^Earliest ship date .*, set by the 17-day lead time of Entry Door System/),
  ).toBeVisible()
  await expect(delivery.getByLabel('Needed on site')).toHaveValue(plusDays(12))
  await expect(delivery.getByRole('status')).toHaveText(/5 days after your need-by date\.$/)
})

test('the quote outcomes page is a concept that counts the sample cohort', async ({ page }) => {
  await page
    .getByRole('navigation', { name: 'Main' })
    .getByRole('link', { name: 'Insights' })
    .click()
  await expect(page.getByRole('heading', { name: 'Quote outcomes' })).toBeVisible()
  await expect(page.getByText('Concept: not implemented')).toBeVisible()
  await expect(page.getByTestId('outcomes-headline')).toHaveText(
    '6 of 10 quotes became orders (60%).',
  )
  await expect(page.getByRole('region', { name: 'To chase' }).getByRole('row')).toHaveCount(3)
})
