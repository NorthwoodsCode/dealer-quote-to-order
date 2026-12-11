import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { entryDoorSchema } from './entryDoorSchema'

// Vitest runs from web/, so the C# sources are one level up.
const root = resolve(process.cwd(), '../src/Domain/Configurator/EntryDoor')
const options = readFileSync(resolve(root, 'EntryDoorOptions.cs'), 'utf8')
const rules = readFileSync(resolve(root, 'EntryDoorRules.cs'), 'utf8')

describe('entryDoorSchema', () => {
  it('lists the options, values and labels of EntryDoorOptions.cs in order', () => {
    const fromSource = [...options.matchAll(/Option\("(\w+)", "([^"]*)", (.*)\),\r?\n/g)].map(
      (match) => ({
        id: match[1],
        label: match[2],
        values: [...match[3].matchAll(/\("((?:[^"\\]|\\.)*)", "((?:[^"\\]|\\.)*)"\)/g)].map(
          (pair) => ({
            value: pair[1].replaceAll('\\"', '"'),
            label: pair[2].replaceAll('\\"', '"'),
          }),
        ),
      }),
    )
    expect(fromSource).toHaveLength(15)
    expect(entryDoorSchema.options.map(({ id, label, values }) => ({ id, label, values }))).toEqual(
      fromSource,
    )
    for (const option of entryDoorSchema.options) {
      expect(option.defaultValue).toBe(option.values[0].value)
    }
  })

  it('lists the rules of EntryDoorRules.cs in order, with kind and description', () => {
    const kinds: Record<string, string> = {
      Excludes: 'excludes',
      Requires: 'requires',
      Derived: 'derived',
      Adder: 'adder',
    }
    const fromSource = [
      ...rules.matchAll(/new (Excludes|Requires|Derived|Adder)Rule\(\s*"([^"]+)",\s*"([^"]+)"/g),
    ].map((match) => ({ id: match[2], kind: kinds[match[1]], description: match[3] }))
    expect(fromSource.length).toBeGreaterThan(20)
    expect(entryDoorSchema.rules).toEqual(fromSource)
  })

  it('carries the constants of EntryDoorRules.cs', () => {
    const fromSource = Object.fromEntries(
      [...rules.matchAll(/public const decimal (\w+)In = ([\d.]+)m;/g)].map((match) => [
        match[1].charAt(0).toLowerCase() + match[1].slice(1) + 'In',
        Number(match[2]),
      ]),
    )
    expect(entryDoorSchema.constants).toEqual(fromSource)
  })
})
