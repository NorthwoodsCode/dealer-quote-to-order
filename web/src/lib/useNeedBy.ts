import { useSyncExternalStore } from 'react'
import { isIsoDate } from './needBy'

/** The `sessionStorage` key the need-by date lives under; it dies with the tab. */
export const NEED_BY_KEY = 'northwoods-need-by'

const listeners = new Set<() => void>()

function storage(): Storage | null {
  try {
    return window.sessionStorage
  } catch {
    return null
  }
}

/** The stored need-by date, or an empty string when none is stored or the value is not a date. */
export function readNeedBy(): string {
  const stored = storage()?.getItem(NEED_BY_KEY) ?? ''
  return isIsoDate(stored) ? stored : ''
}

/** Stores the need-by date (an empty string clears it) and tells every mounted field. */
export function writeNeedBy(value: string): void {
  try {
    const store = storage()
    if (value) store?.setItem(NEED_BY_KEY, value)
    else store?.removeItem(NEED_BY_KEY)
  } catch {
    // A full or read-only storage (private browsing) cannot hold the date; the field still shows
    // what the buyer typed until the page is left.
  }
  listeners.forEach((listener) => listener())
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

function serverSnapshot(): string {
  return ''
}

/** The need-by date shared by the configurator and the cart, and its setter. */
export function useNeedBy(): [string, (value: string) => void] {
  const value = useSyncExternalStore(subscribe, readNeedBy, serverSnapshot)
  return [value, writeNeedBy]
}
