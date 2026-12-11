import { describe, expect, it } from 'vitest'
import { readXsrfToken } from './xsrf'

describe('readXsrfToken', () => {
  it('reads the XSRF-TOKEN cookie among others', () => {
    expect(readXsrfToken('a=1; XSRF-TOKEN=abc%3D; b=2')).toBe('abc=')
  })

  it('returns undefined when the cookie is absent', () => {
    expect(readXsrfToken('a=1; b=2')).toBeUndefined()
    expect(readXsrfToken('')).toBeUndefined()
  })

  it('reads document.cookie by default', () => {
    document.cookie = 'XSRF-TOKEN=from-document'
    expect(readXsrfToken()).toBe('from-document')
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT'
    expect(readXsrfToken()).toBeUndefined()
  })
})
