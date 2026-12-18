import { describe, expect, it } from 'vitest'
import type { EdiComparison } from '../api/storefrontApi'
import { reconciliationVerdict } from './edi'

const row = (comparison: EdiComparison) => ({ comparison })

describe('reconciliationVerdict', () => {
  it('calls the lines clean only when every compared line matched and nothing is waiting', () => {
    expect(reconciliationVerdict([row('matched'), row('matched'), row('rejected')])).toBe(
      'Every invoiced line carries its acknowledged price.',
    )
  })

  it('names what is still waiting before any verdict, with the lines compared so far', () => {
    expect(reconciliationVerdict([row('pending'), row('pending'), row('pending')])).toBe(
      'Not compared yet: 3 pending.',
    )
    expect(
      reconciliationVerdict([row('matched'), row('differs'), row('ambiguous'), row('unmatched')]),
    ).toBe('Not compared yet: 1 ambiguous, 1 unmatched; 2 compared so far, 1 differing.')
  })

  it('never calls a set clean when no line was compared', () => {
    expect(reconciliationVerdict([row('rejected')])).toBe('No line to compare.')
    expect(reconciliationVerdict([])).toBe('No line to compare.')
  })

  it('counts the differing lines when some were invoiced at another price', () => {
    expect(reconciliationVerdict([row('matched'), row('differs'), row('matched')])).toBe(
      '1 of 3 invoiced lines differ from the acknowledgment.',
    )
  })
})
