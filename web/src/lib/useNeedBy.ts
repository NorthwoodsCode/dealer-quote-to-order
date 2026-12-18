import { useSyncExternalStore } from 'react'
import { isIsoDate } from './needBy'

/** The `sessionStorage` key the need-by date lives under; it dies with the tab. */
export const NEED_BY_KEY = 'northwoods-need-by'

const listeners = new Set<() => void>()

/** What the buyer typed, kept here too so a blocked or full store (private browsing) does not clear the field. */
let typed = ''

/** Set once the store has refused a read or a write; from then on the field lives in `typed` alone. */
let storeUnavailable = false

function store(): Storage | null {
  if (storeUnavailable) return null
  try {
    return window.sessionStorage
  } catch {
    storeUnavailable = true
    return null
  }
}

function clean(value: string): string {
  return isIsoDate(value) ? value : ''
}

/** The need-by date: from the session store, or from what was typed when the store is unavailable; an empty string when there is none. */
export function readNeedBy(): string {
  const session = store()
  if (session) {
    try {
      return clean(session.getItem(NEED_BY_KEY) ?? '')
    } catch {
      storeUnavailable = true
    }
  }
  return clean(typed)
}

/** Stores the need-by date (an empty string clears it) and tells every mounted field. */
export function writeNeedBy(value: string): void {
  typed = value
  const session = store()
  if (session) {
    try {
      if (value) session.setItem(NEED_BY_KEY, value)
      else session.removeItem(NEED_BY_KEY)
    } catch {
      storeUnavailable = true
    }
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
