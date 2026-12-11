import { expect, test } from '@playwright/test'
import { listEdiDocuments, resetDemo } from '../support/api'
import { cleanPo, dropFixture, inbound850Row, openEdiDocuments } from '../support/edi'
import { signInAs, users } from '../support/session'

test.beforeEach(async () => {
  await resetDemo()
})

test('[hand-written] shipping the ERP order of an EDI order invoices it and writes the 856 and 810', async ({
  page,
}) => {
  await signInAs(page, users.ops)
  await dropFixture(page, 'clean')
  const documents = page.getByRole('table', { name: 'EDI documents' })
  await expect(inbound850Row(documents, cleanPo).getByText('Ordered')).toBeVisible({
    timeout: 30_000,
  })

  await page.goto('/ops')
  const erp = page.getByRole('region', { name: /^ERP/ })
  const ship = erp.getByRole('button', { name: /^Ship order CO\d{6}$/ })
  await expect(ship).toBeVisible({ timeout: 30_000 })
  await ship.click()
  await expect(erp.getByRole('status')).toContainText('Shipped by DMFL')
  await expect(erp.getByRole('status')).toContainText('IN000001')
  await expect(erp.getByRole('status')).toContainText('is Invoiced')
  await expect(ship).toHaveCount(0)

  await page.goto('/orders/W-000001')
  await expect(page.getByText('Invoiced', { exact: true }).first()).toBeVisible()
  const shipment = page.getByRole('region', { name: 'Shipment' })
  await expect(shipment).toContainText('DMFL')
  await expect(shipment).toContainText('BOL000001')
  await expect(shipment.getByText(/^[0-9]{18}$/).first()).toBeVisible()
  await expect(page.getByRole('region', { name: 'Invoice' })).toContainText('IN000001')

  await openEdiDocuments(page, '?webOrderNumber=W-000001')
  await expect(documents.getByRole('link', { name: /^Open 856 document/ })).toBeVisible()
  await expect(documents.getByRole('link', { name: /^Open 810 document/ })).toBeVisible()
  const types = (await listEdiDocuments({ webOrderNumber: 'W-000001' })).map(
    (document) => document.type,
  )
  expect(types).toEqual(expect.arrayContaining(['856', '810']))
})
