import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { openRoute } from './support'

interface ParityCase {
  name?: string
  customerId: string | null
  qty: number
  selections: Record<string, unknown>
  expected: Record<string, unknown>
}

const fixturePath = fileURLToPath(
  new URL('../../fixtures/preview-configurations.json', import.meta.url),
)
const fixture: unknown = JSON.parse(readFileSync(fixturePath, 'utf8'))
const cases: ParityCase[] = Array.isArray(fixture)
  ? (fixture as ParityCase[])
  : (fixture as { cases: ParityCase[] }).cases

/** Drops the two price fields that legitimately differ between the Api and the preview. */
function normalize(value: unknown): unknown {
  const copy = structuredClone(value) as { price?: Record<string, unknown> | null }
  if (copy.price) {
    delete copy.price.asOf
    delete copy.price.source
  }
  return copy
}

test('the in-browser rules agree with the Api on every shared configuration', async ({ page }) => {
  expect(cases).toHaveLength(20)

  await openRoute(page, '/configure/entry-door')
  await expect(page.getByRole('heading', { name: 'Sizes' })).toBeVisible()
  await page.waitForFunction(() => typeof window.northwoodsPreview !== 'undefined')

  for (const [index, testCase] of cases.entries()) {
    const label = `case ${index + 1} ${testCase.name ?? ''}`
    const actual = (await page.evaluate(
      ([selections, qty, customerId]) =>
        window.northwoodsPreview.validate(selections, qty, customerId ?? undefined),
      [testCase.selections, testCase.qty, testCase.customerId] as const,
    )) as { price?: { source?: unknown; asOf?: unknown } | null }
    if (testCase.customerId === null) {
      expect(actual.price, label).toBeUndefined()
    } else {
      // The two fields normalize() drops are still checked: the preview stamps its own source.
      expect(actual.price?.source, label).toBe('simulated')
      expect(typeof actual.price?.asOf, label).toBe('string')
    }
    expect(normalize(actual), label).toEqual(normalize(testCase.expected))
  }
})
