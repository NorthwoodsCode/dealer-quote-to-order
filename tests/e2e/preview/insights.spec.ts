import { expect, test } from '@playwright/test'
import { openRoute, signInAsHometown } from './support'

function plusDays(days: number): string {
  const date = new Date()
  date.setDate(date.getDate() + days)
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${date.getFullYear()}-${month}-${day}`
}

test('the quote outcomes concept page and its ribbon are in the preview', async ({ page }) => {
  await openRoute(page, '/insights/quote-outcomes')
  await expect(page.getByRole('heading', { name: 'Quote outcomes' })).toBeVisible()
  await expect(page.getByText('Concept: not implemented')).toBeVisible()
  await expect(page.getByTestId('outcomes-headline')).toHaveText(
    '6 of 10 quotes became orders (60%).',
  )
})

test('the configurator checks a need-by date against the lead time in the browser', async ({
  page,
}) => {
  await signInAsHometown(page)
  await openRoute(page, '/configure/entry-door')
  const summary = page.getByRole('region', { name: 'Order summary' })
  await expect(summary.getByText('Lead time: 10 days')).toBeVisible()
  await summary.getByLabel('Needed on site').fill(plusDays(3))
  await expect(summary.getByRole('status')).toHaveText(
    /\(10-day lead time\), 7 days after your need-by date\.$/,
  )
})
