import { describe, expect, it } from 'vitest'
import { CHAOS_OFF, chaosActive } from './ChaosSettingsText'

describe('chaosActive', () => {
  it('is empty when everything is off or missing', () => {
    expect(chaosActive(CHAOS_OFF)).toEqual([])
    expect(chaosActive({})).toEqual([])
  })

  it('names each setting that is on, in a fixed order', () => {
    expect(
      chaosActive({ latencyMs: 3000, errorRate: 0.25, down: true, timeoutAfterCommit: true }),
    ).toEqual(['ERP down', '3000 ms latency', '25% of calls fail', 'next Confirm response lost'])
  })
})
