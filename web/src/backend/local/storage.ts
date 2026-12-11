import type { PreviewRuntime } from '../../preview/wasm'

/** The slice of `localStorage` the local backend uses; tests pass a fake. */
export interface KeyValueStore {
  getItem(key: string): string | null
  setItem(key: string, value: string): void
  removeItem(key: string): void
}

/** Everything the local backend needs from its surroundings. */
export interface LocalContext {
  store: KeyValueStore
  /** Loads the WebAssembly rules runtime; called only by configurator and pricing handlers. */
  loadRuntime: () => Promise<PreviewRuntime>
  /** The current time. */
  now: () => Date
  /** A new unique id for carts and cart lines. */
  newId: () => string
}

/** Storage keys, as documented in docs/PREVIEW_MODE.md. */
export const keys = {
  session: 'ndsp.session',
  sequence: 'ndsp.sequence',
  cart: (customerId: string) => `ndsp.cart.${customerId}`,
  orders: (customerId: string) => `ndsp.orders.${customerId}`,
}

/** Reads and parses a JSON value; a missing or damaged value is `undefined`. */
export function readJson<T>(store: KeyValueStore, key: string): T | undefined {
  const text = store.getItem(key)
  if (text === null) return undefined
  try {
    return JSON.parse(text) as T
  } catch {
    return undefined
  }
}

/** Serializes and stores a JSON value. */
export function writeJson(store: KeyValueStore, key: string, value: unknown): void {
  store.setItem(key, JSON.stringify(value))
}
