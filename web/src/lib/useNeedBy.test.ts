import { afterEach, describe, expect, it } from 'vitest'
import { NEED_BY_KEY, readNeedBy, writeNeedBy } from './useNeedBy'

const realStorage = Object.getOwnPropertyDescriptor(window, 'sessionStorage')

function blockStorage(): void {
  Object.defineProperty(window, 'sessionStorage', {
    configurable: true,
    get() {
      throw new Error('storage is blocked')
    },
  })
}

describe('the need-by store', () => {
  afterEach(() => {
    if (realStorage) Object.defineProperty(window, 'sessionStorage', realStorage)
    window.sessionStorage.clear()
  })

  it('round-trips a date through the session store and ignores a stored non-date', () => {
    writeNeedBy('2026-12-28')
    expect(window.sessionStorage.getItem(NEED_BY_KEY)).toBe('2026-12-28')
    expect(readNeedBy()).toBe('2026-12-28')
    writeNeedBy('')
    expect(window.sessionStorage.getItem(NEED_BY_KEY)).toBeNull()
    expect(readNeedBy()).toBe('')
    window.sessionStorage.setItem(NEED_BY_KEY, 'not a date')
    expect(readNeedBy()).toBe('')
  })

  it('keeps what the buyer typed when the store is blocked', () => {
    blockStorage()
    expect(readNeedBy()).toBe('')
    writeNeedBy('2027-01-05')
    expect(readNeedBy()).toBe('2027-01-05')
    writeNeedBy('')
    expect(readNeedBy()).toBe('')
  })
})
