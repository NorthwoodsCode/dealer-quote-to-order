import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  applyTheme,
  effectiveTheme,
  readPreference,
  setPreference,
  startThemeSync,
  THEME_KEY,
  useEffectiveTheme,
} from './theme'

type Listener = () => void

function stubMatchMedia(initiallyDark: boolean) {
  let matches = initiallyDark
  const listeners = new Set<Listener>()
  vi.stubGlobal(
    'matchMedia',
    vi.fn(() => ({
      get matches() {
        return matches
      },
      addEventListener: (_: string, listener: Listener) => listeners.add(listener),
      removeEventListener: (_: string, listener: Listener) => listeners.delete(listener),
    })),
  )
  return {
    set(dark: boolean) {
      matches = dark
      listeners.forEach((listener) => listener())
    },
    listenerCount: () => listeners.size,
  }
}

beforeEach(() => {
  window.localStorage.clear()
  delete document.documentElement.dataset.theme
})

afterEach(() => {
  window.localStorage.clear()
})

describe('theme', () => {
  it('defaults to system and resolves light when matchMedia is missing', () => {
    expect(readPreference()).toBe('system')
    expect(effectiveTheme('system')).toBe('light')
  })

  it('resolves the system preference from matchMedia', () => {
    stubMatchMedia(true)
    expect(effectiveTheme('system')).toBe('dark')
    stubMatchMedia(false)
    expect(effectiveTheme('system')).toBe('light')
  })

  it('pins dark, persists it and ignores the system scheme', () => {
    stubMatchMedia(false)
    setPreference('dark')
    expect(window.localStorage.getItem(THEME_KEY)).toBe('dark')
    expect(readPreference()).toBe('dark')
    expect(document.documentElement.dataset.theme).toBe('dark')
  })

  it('removes the stored key when set back to system', () => {
    stubMatchMedia(false)
    setPreference('dark')
    setPreference('system')
    expect(window.localStorage.getItem(THEME_KEY)).toBeNull()
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('ignores an unknown stored value', () => {
    window.localStorage.setItem(THEME_KEY, 'sepia')
    expect(readPreference()).toBe('system')
  })

  it('re-applies on a media change while following the system and stops after cleanup', () => {
    const media = stubMatchMedia(false)
    const stop = startThemeSync()
    expect(document.documentElement.dataset.theme).toBe('light')
    media.set(true)
    expect(document.documentElement.dataset.theme).toBe('dark')
    stop()
    expect(media.listenerCount()).toBe(0)
  })

  it('keeps a pinned theme when the system scheme changes', () => {
    const media = stubMatchMedia(false)
    setPreference('light')
    startThemeSync()
    media.set(true)
    expect(document.documentElement.dataset.theme).toBe('light')
    applyTheme()
    expect(document.documentElement.dataset.theme).toBe('light')
  })
})

describe('useEffectiveTheme', () => {
  it('reflects setPreference and a media change while following the system', () => {
    const media = stubMatchMedia(false)
    const stop = startThemeSync()
    try {
      const { result } = renderHook(() => useEffectiveTheme())
      expect(result.current).toBe('light')
      act(() => setPreference('dark'))
      expect(result.current).toBe('dark')
      act(() => setPreference('system'))
      expect(result.current).toBe('light')
      act(() => media.set(true))
      expect(result.current).toBe('dark')
    } finally {
      stop()
    }
  })
})
