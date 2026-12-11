import { expect, test } from '@playwright/test'
import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { openRoute } from './support'

interface FixtureEntry {
  name: string
  partnerId: string
  file: string
}

const fixtureDir = fileURLToPath(new URL('../../../edi/fixtures/', import.meta.url))
const manifest = JSON.parse(readFileSync(`${fixtureDir}fixtures.json`, 'utf8')) as FixtureEntry[]

function golden(name: string, type: '997' | '855'): string | undefined {
  try {
    return readFileSync(`${fixtureDir}expected/${name}.${type}.edi`, 'utf8')
  } catch {
    return undefined
  }
}

/** Blanks the fields that come from the clock (ISA09/10, GS04/05, BAK04) and the control numbers. */
function normalize(text: string | undefined): string | undefined {
  return text
    ?.replace(/^(ISA(?:\*[^*]*){8})\*[^*]*\*[^*]*/gm, '$1*DATE*TIME')
    .replace(/^(GS(?:\*[^*]*){3})\*[^*]*\*[^*]*/gm, '$1*DATE*TIME')
    .replace(/^(BAK(?:\*[^*]*){3})\*[0-9]{8}/gm, '$1*DATE')
    .replace(/^(ISA(?:\*[^*]*){12})\*[0-9]{9}/gm, '$1*CONTROL')
    .replace(/^IEA\*1\*[0-9]{9}/gm, 'IEA*1*CONTROL')
    .replace(/^GS((?:\*[^*]*){5})\*[0-9]+/gm, 'GS$1*CONTROL')
    .replace(/^GE\*1\*[0-9]+/gm, 'GE*1*CONTROL')
    .replace(/^ST\*(997|855)\*[0-9]+/gm, 'ST*$1*CONTROL')
    .replace(/^SE\*([0-9]+)\*[0-9]+/gm, 'SE*$1*CONTROL')
}

test('[hand-written] the in-browser pipeline writes the committed acknowledgments for every fixture', async ({
  page,
}) => {
  expect(manifest).toHaveLength(7)
  await openRoute(page, '/edi/playground')
  await expect(page.getByRole('heading', { name: 'EDI playground' })).toBeVisible()
  await page.waitForFunction(() => typeof window.northwoodsPreview !== 'undefined')

  for (const entry of manifest) {
    const content = readFileSync(`${fixtureDir}${entry.file}`, 'utf8')
    const actual = await page.evaluate(
      ([partnerId, text]) => window.northwoodsPreview.edi(partnerId, text),
      [entry.partnerId, content] as const,
    )
    expect(normalize(actual.ack997), `${entry.name} 997`).toBe(normalize(golden(entry.name, '997')))
    expect(normalize(actual.ack855), `${entry.name} 855`).toBe(normalize(golden(entry.name, '855')))
  }
})
