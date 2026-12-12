import { useSyncExternalStore } from 'react'

export type ThemePreference = 'system' | 'light' | 'dark'
export type EffectiveTheme = 'light' | 'dark'

export const THEME_KEY = 'northwoods-theme'
const DARK_QUERY = '(prefers-color-scheme: dark)'

const listeners = new Set<() => void>()

function darkQuery(): MediaQueryList | null {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function'
    ? window.matchMedia(DARK_QUERY)
    : null
}

function storage(): Storage | null {
  try {
    return window.localStorage
  } catch {
    return null
  }
}

export function readPreference(): ThemePreference {
  const stored = storage()?.getItem(THEME_KEY)
  return stored === 'light' || stored === 'dark' ? stored : 'system'
}

export function effectiveTheme(preference: ThemePreference): EffectiveTheme {
  if (preference !== 'system') return preference
  return darkQuery()?.matches ? 'dark' : 'light'
}

export function applyTheme(): void {
  document.documentElement.dataset.theme = effectiveTheme(readPreference())
}

export function setPreference(preference: ThemePreference): void {
  try {
    const store = storage()
    if (preference === 'system') store?.removeItem(THEME_KEY)
    else store?.setItem(THEME_KEY, preference)
  } catch {
    // A full or read-only storage (private browsing) loses the choice across loads but not the theme.
  }
  applyTheme()
  listeners.forEach((listener) => listener())
}

/** Applies the effective theme now and again whenever the operating system's scheme changes. */
export function startThemeSync(): () => void {
  applyTheme()
  const query = darkQuery()
  query?.addEventListener('change', applyTheme)
  return () => query?.removeEventListener('change', applyTheme)
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

export function useThemePreference(): [ThemePreference, (preference: ThemePreference) => void] {
  const preference = useSyncExternalStore(subscribe, readPreference, () => 'system' as const)
  return [preference, setPreference]
}
