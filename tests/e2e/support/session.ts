import { expect, type Page } from '@playwright/test'

/** Seeded user emails. */
export const users = {
  hometown: 'buyer@hometown.demo',
  lakeside: 'buyer@lakeside.demo',
  ops: 'ops@northwoods.demo',
} as const

const displayNames: Record<string, string> = {
  [users.hometown]: 'Hometown Buyer',
  [users.lakeside]: 'Lakeside Buyer',
  [users.ops]: 'Northwoods Ops',
}

/** Signs in through the /sign-in page by clicking the user's option and waits for the layout to show them. */
export async function signInAs(page: Page, email: string): Promise<void> {
  const name = displayNames[email]
  if (!name) throw new Error(`unknown seeded user: ${email}`)
  await page.goto('/sign-in')
  await page.getByRole('button', { name: new RegExp(name) }).click()
  await expect(page.getByText(`Signed in as ${name}`)).toBeVisible()
}

/** Signs out through the layout button and waits until the sign-in link is back. */
export async function signOut(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByRole('link', { name: 'Sign in as…' })).toBeVisible()
}
