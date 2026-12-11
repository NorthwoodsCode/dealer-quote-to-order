import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { signInAs, signOut, users } from '../support/session'

test.beforeEach(async () => {
  await resetDemo()
})

test('home shows the demo badge and the three call-to-action cards', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByText('Demo: fictional company and data')).toBeVisible()
  for (const name of ['Browse products', 'Configure a door', 'Your cart']) {
    await expect(page.getByRole('heading', { name, level: 2 })).toBeVisible()
  }
})

test('sign-in lists the three seeded users', async ({ page }) => {
  await page.goto('/sign-in')
  for (const name of ['Hometown Buyer', 'Lakeside Buyer', 'Northwoods Ops']) {
    await expect(page.getByRole('button', { name: new RegExp(name) })).toBeVisible()
  }
})

test('signing in shows the user in the layout and signing out hides it', async ({ page }) => {
  await signInAs(page, users.hometown)
  await expect(page.getByText(/Signed in as Hometown Buyer/)).toBeVisible()
  await signOut(page)
  await expect(page.getByText(/Signed in as/)).toBeHidden()
})

test('an unknown route shows the not-found page', async ({ page }) => {
  await page.goto('/no/such/page')
  await expect(page.getByRole('heading', { name: '404: page not found' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Back to the home page' })).toBeVisible()
})
