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
    // A full or read-only storage (private browsing) cannot hold the choice, so the theme keeps
    // following the system scheme.
  }
  applyTheme()
  notify()
}

function notify(): void {
  listeners.forEach((listener) => listener())
}

function followSystemChange(): void {
  applyTheme()
  notify()
}

/**
 * Applies the effective theme now and again whenever the operating system's scheme changes, and
 * tells the hooks so a control that shows the effective theme re-renders.
 */
export function startThemeSync(): () => void {
  applyTheme()
  const query = darkQuery()
  query?.addEventListener('change', followSystemChange)
  return () => query?.removeEventListener('change', followSystemChange)
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** The theme in effect now: the stored choice, else the system scheme (light on the server). */
export function useEffectiveTheme(): EffectiveTheme {
  return useSyncExternalStore(
    subscribe,
    () => effectiveTheme(readPreference()),
    () => 'light' as const,
  )
}
