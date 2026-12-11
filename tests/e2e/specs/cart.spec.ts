import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, users } from '../support/session'
import { sixPanelDoor } from '../support/storefront'

test.beforeEach(async () => {
  await resetDemo()
})

test('adding twice merges the line, the quantity can change and the line can be removed', async ({
  page,
}) => {
  await signInAs(page, users.hometown)
  await page.goto(`/products/${sixPanelDoor}`)

  const quantity = page.getByLabel('Quantity')
  const addToCart = page.getByRole('button', { name: 'Add to cart' })
  const added = page.getByText('Added to your cart.')

  await addToCart.click()
  await expect(added).toBeVisible()
  await quantity.fill('2')
  await expect(added).toBeHidden()
  await expect(addToCart).toBeEnabled()
  await addToCart.click()
  await expect(added).toBeVisible()

  await page.goto('/cart')
  const lineQuantity = page.getByRole('spinbutton', { name: /^Quantity for / })
  await expect(lineQuantity).toHaveCount(1)
  await expect(lineQuantity).toHaveValue('3')

  const row = page.getByRole('row').filter({ has: lineQuantity })
  const extended = row.getByRole('cell').nth(4)
  const before = await extended.innerText()

  await lineQuantity.fill('5')
  await page.getByRole('button', { name: 'Update' }).click()
  await expect(extended).not.toHaveText(before)
  await expect(lineQuantity).toHaveValue('5')

  await page.getByRole('button', { name: /^Remove / }).click()
  await expect(page.getByText('Your cart is empty.')).toBeVisible()
})
