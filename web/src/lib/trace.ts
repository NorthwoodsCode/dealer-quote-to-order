function randomHex(bytes: number): string {
  const values = new Uint8Array(bytes)
  crypto.getRandomValues(values)
  return Array.from(values, (value) => value.toString(16).padStart(2, '0')).join('')
}

/**
 * Starts a new W3C trace for one request.
 * @returns The `traceparent` header value: `00-<32 hex trace id>-<16 hex span id>-01`.
 */
export function newTraceparent(): string {
  return `00-${randomHex(16)}-${randomHex(8)}-01`
}
