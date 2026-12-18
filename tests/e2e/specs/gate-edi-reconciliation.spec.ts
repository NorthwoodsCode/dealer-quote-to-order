import { expect, test } from '@playwright/test'
import { resetDemo } from '../support/api'
import { dropFixture, inbound850Row, priceVariancePo } from '../support/edi'
import { signInAs, users } from '../support/session'

test.beforeEach(async () => {
  await resetDemo()
})

test('the acknowledged price is compared with the invoiced one once the EDI order ships', async ({
  page,
}) => {
  await signInAs(page, users.ops)
  await dropFixture(page, 'price-variance')
  const documents = page.getByRole('table', { name: 'EDI documents' })
  await expect(inbound850Row(documents, priceVariancePo).getByText('Ordered')).toBeVisible({
    timeout: 30_000,
  })

  const section = page.getByRole('region', { name: 'Acknowledged against invoiced' })
  await expect(section).toContainText('3 pending', { timeout: 30_000 })
  const table = section.getByRole('table', { name: 'Reconciliation' })
  const posts = table.getByRole('row').filter({ hasText: 'CORNER-POST-OS' })
  await expect(posts).toContainText('pending')
  await expect(posts).toContainText('$19.80')
  await expect(posts).toContainText('$19.47')

  await page.goto('/ops')
  const erp = page.getByRole('region', { name: /^ERP/ })
  const ship = erp.getByRole('button', { name: /^Ship order CO\d{6}$/ })
  await expect(ship).toBeVisible({ timeout: 30_000 })
  await ship.click()
  await expect(erp.getByRole('status')).toContainText('is Invoiced')

  await page.goto('/ops/edi')
  await expect(section).toContainText(
    'BIGBOX: +$9.90 net on 3 invoiced lines (1 differing, absolute $9.90), 0 pending',
    { timeout: 30_000 },
  )
  await expect(posts).toContainText('differs')
  await expect(posts).toContainText('+$9.90')
  await expect(posts).toContainText('IN000001')
  await section.getByLabel('Only differences').check()
  await expect(table.getByRole('row')).toHaveCount(2)

  await inbound850Row(documents, priceVariancePo)
    .getByRole('link', { name: /^Open 850 document/ })
    .click()
  await expect(
    page.getByText(
      'First difference: line 2, acknowledged $19.80, invoiced $19.47 (+$9.90 over the line).',
    ),
  ).toBeVisible()
  await expect(page.getByRole('table', { name: 'Reconciliation' }).getByRole('row')).toHaveCount(4)
})
