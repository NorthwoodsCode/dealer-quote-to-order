import { describe, expect, it } from 'vitest'
import { getLastTraceId, newTraceparent } from './trace'

describe('newTraceparent', () => {
  it('builds a version 00 traceparent with a 32 hex trace id and a 16 hex span id', () => {
    expect(newTraceparent()).toMatch(/^00-[0-9a-f]{32}-[0-9a-f]{16}-01$/)
  })

  it('uses a new trace id each time and remembers the last one', () => {
    const first = newTraceparent()
    const second = newTraceparent()
    expect(first.split('-')[1]).not.toBe(second.split('-')[1])
    expect(getLastTraceId()).toBe(second.split('-')[1])
  })
})
