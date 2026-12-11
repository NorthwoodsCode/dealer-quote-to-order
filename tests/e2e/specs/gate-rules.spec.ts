import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { choose, openConfigurator } from '../support/storefront'

const fireNeedsSteel = 'A 20-minute fire rating requires a steel slab.'
const fireNeedsSpring = 'A 20-minute fire rating requires spring hinges.'

test.beforeEach(async ({ page }) => {
  await resetDemo()
  await signInAs(page, users.hometown)
  await openConfigurator(page)
})

test('a fire rating on a fiberglass door lists its violations and blocks the cart', async ({
  page,
}) => {
  await choose(page, 'Material', 'Fiberglass')
  await choose(page, 'Fire rating', '20 minute')

  const alert = page.getByRole('alert')
  await expect(alert.getByText(fireNeedsSteel)).toBeVisible()
  await expect(alert.getByText(fireNeedsSpring)).toBeVisible()
  await expect(page.getByRole('radiogroup', { name: 'Material', exact: true })).toHaveAttribute(
    'aria-invalid',
    'true',
  )
  await expect(page.getByRole('button', { name: 'Add to cart' })).toBeDisabled()
  await expect(page.getByText('Fix the problems listed above first.')).toBeVisible()
})

test('steel and spring hinges clear the violations and add the fire adder', async ({ page }) => {
  await choose(page, 'Material', 'Fiberglass')
  await choose(page, 'Fire rating', '20 minute')
  await expect(page.getByText(fireNeedsSteel)).toBeVisible()

  await choose(page, 'Material', 'Steel')
  await choose(page, 'Hinges', 'Spring')

  await expect(page.getByText(fireNeedsSteel)).toBeHidden()
  await expect(page.getByText(fireNeedsSpring)).toBeHidden()
  await expect(page.getByRole('row', { name: /20-minute fire rating/ })).toContainText('150.00')
  await expect(page.getByRole('button', { name: 'Add to cart' })).toBeEnabled()
})

test('the sizes table shows the rough opening and follows the sidelites', async ({ page }) => {
  await expect(page.getByRole('row', { name: /^Unit width/ })).toContainText('38 in')
  await expect(page.getByRole('row', { name: /^Rough opening width/ })).toContainText('38.5 in')
  await expect(page.getByRole('row', { name: /^Unit height/ })).toContainText('82.25 in')
  await expect(page.getByRole('row', { name: /^Rough opening height/ })).toContainText('82.75 in')

  await choose(page, 'Sidelites', 'Left')
  await choose(page, 'Sidelite width', '12 in')

  await expect(page.getByRole('row', { name: /^Unit width/ })).toContainText('51.25 in')
  await expect(page.getByRole('row', { name: /^Rough opening width/ })).toContainText('51.75 in')
})
