import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'

const NodeRequest = globalThis.Request

// Node's Request rejects relative URLs; browsers resolve them against the page origin.
class OriginRelativeRequest extends NodeRequest {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === 'string' ? new URL(input, window.location.href) : input, init)
  }
}
globalThis.Request = OriginRelativeRequest

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})
