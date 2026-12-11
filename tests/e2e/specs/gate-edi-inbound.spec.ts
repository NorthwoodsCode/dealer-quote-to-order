import { expect, test } from '@playwright/test'
import { listEdiDocuments, resetDemo } from '../support/api'
import { dropFixture, inbound850Row, openEdiDocuments, priceVariancePo } from '../support/edi'
import { signInAs, users } from '../support/session'

test.beforeEach(async () => {
  await resetDemo()
})

test('[hand-written] an 850 with price variances becomes an order at contract prices with its 997, 855 and variance rows', async ({
  page,
}) => {
  await signInAs(page, users.ops)
  await dropFixture(page, 'price-variance')

  const documents = page.getByRole('table', { name: 'EDI documents' })
  const row = inbound850Row(documents, priceVariancePo)
  await expect(row.getByText('Ordered')).toBeVisible({ timeout: 30_000 })
  await expect(documents.getByRole('link', { name: /^Open 997 document/ })).toBeVisible()
  await expect(documents.getByRole('link', { name: /^Open 855 document/ })).toBeVisible()
  await expect(row.getByRole('link', { name: 'W-000001' })).toBeVisible()

  await row.getByRole('link', { name: /^Open 850 document/ }).click()
  await expect(page).toHaveURL(/\/ops\/edi\/\d+$/)
  await expect(page.getByLabel('Raw document')).toContainText('ISA*')
  await expect(page.getByLabel('Raw document')).toContainText(priceVariancePo)
  await expect(page.getByRole('table', { name: 'Segments' })).toContainText('PO1')
  const mapped = page.getByRole('table', { name: 'Mapped lines' })
  await expect(mapped.getByText('price-changed (IP)').first()).toBeVisible()
  await expect(mapped.getByText('+$56.40')).toBeVisible()
  await expect(page.getByRole('link', { name: /^outbound 997/ })).toBeVisible()
  await expect(page.getByRole('link', { name: /^outbound 855/ })).toBeVisible()

  await page.getByRole('link', { name: 'Order W-000001' }).click()
  await expect(page.getByRole('heading', { name: 'Order W-000001' })).toBeVisible()
  await expect(page.getByText(/^EDI 850 from BIGBOX, file /)).toBeVisible()
  await expect(page.getByText(priceVariancePo).first()).toBeVisible()

  await openEdiDocuments(page)
  const report = page.getByRole('table', { name: 'Variance report' })
  await expect(
    report.getByRole('row').filter({ hasText: priceVariancePo }).filter({ hasText: '+$56.40' }),
  ).toBeVisible()

  const linked = await listEdiDocuments({ webOrderNumber: 'W-000001' })
  expect(linked.map((document) => document.type)).toContain('850')
})
