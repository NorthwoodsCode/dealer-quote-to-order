import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { openRoute } from './support'

interface ParityCase {
  name?: string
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
    const actual = await page.evaluate(
      (selections) => window.northwoodsPreview.validate(selections, 1, 'HOMETOWN'),
      testCase.selections,
    )
    expect(normalize(actual), `case ${index + 1} ${testCase.name ?? ''}`).toEqual(
      normalize(testCase.expected),
    )
  }
})
