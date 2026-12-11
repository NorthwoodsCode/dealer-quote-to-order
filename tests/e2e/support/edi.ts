import { expect, type Locator, type Page } from '@playwright/test'

/** The PO number of the `price-variance` fixture. */
export const priceVariancePo = '4500012348'

/** The PO number of the `clean` fixture. */
export const cleanPo = '4500012345'

/** Opens the EDI documents page and returns the table of documents. */
export async function openEdiDocuments(page: Page, query = ''): Promise<Locator> {
  await page.goto(`/ops/edi${query}`)
  await expect(page.getByRole('heading', { name: 'EDI documents' })).toBeVisible()
  return page.getByRole('table', { name: 'EDI documents' })
}

/** Drops a fixture into the partner's inbox with the form on /ops/edi and waits for the confirmation. */
export async function dropFixture(page: Page, fixture: string): Promise<void> {
  await page.goto('/ops/edi')
  const form = page.getByRole('form', { name: 'Drop a fixture' })
  await expect(form.getByRole('option', { name: fixture, exact: true })).toBeAttached()
  await form.getByLabel('Fixture').selectOption(fixture)
  await form.getByRole('button', { name: 'Drop fixture' }).click()
  await expect(page.getByText(new RegExp(`^Dropped .*${fixture}`))).toBeVisible()
}

/** The row of the inbound 850 for a PO number. */
export function inbound850Row(documents: Locator, poNumber: string): Locator {
  return documents
    .getByRole('row')
    .filter({ hasText: poNumber })
    .filter({ has: documents.page().getByRole('link', { name: /^Open 850 document/ }) })
}
