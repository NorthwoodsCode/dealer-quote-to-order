import { expect, test } from '@playwright/test'
import { openRoute } from './support'

test('the playground runs a fixture in the browser and shows the segments, the status and both acknowledgments', async ({
  page,
}) => {
  await openRoute(page, '/edi/playground')
  await expect(page.getByRole('heading', { name: 'EDI playground' })).toBeVisible()
  await expect(page.getByText('Simulated', { exact: true })).toHaveCount(0)

  const fixture = page.getByLabel('Fixture')
  await expect(fixture.getByRole('option', { name: /^Clean order/ })).toBeAttached()
  await fixture.selectOption('clean')
  await expect(page.getByLabel('850 content')).toHaveValue(/^ISA\*/)
  await page.getByRole('button', { name: 'Run' }).click()

  const segments = page.getByRole('table', { name: 'Segments' })
  await expect(segments.getByRole('cell', { name: 'ISA', exact: true })).toBeVisible({
    timeout: 60_000,
  })
  await expect(segments.getByRole('cell', { name: 'GS', exact: true })).toBeVisible()
  await expect(segments.getByRole('cell', { name: 'ST', exact: true })).toBeVisible()
  await expect(page.getByText('accepted', { exact: true })).toBeVisible()
  await expect(page.getByLabel('997 text')).toContainText('ST*997')
  await expect(page.getByLabel('855 text')).toContainText('ST*855')
})
