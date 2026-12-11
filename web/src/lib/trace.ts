let lastTraceId: string | undefined

function randomHex(bytes: number): string {
  const values = new Uint8Array(bytes)
  crypto.getRandomValues(values)
  return Array.from(values, (value) => value.toString(16).padStart(2, '0')).join('')
}

/**
 * Starts a new W3C trace for one request and remembers its trace id.
 * @returns The `traceparent` header value: `00-<32 hex trace id>-<16 hex span id>-01`.
 */
export function newTraceparent(): string {
  const traceId = randomHex(16)
  lastTraceId = traceId
  return `00-${traceId}-${randomHex(8)}-01`
}

/** The trace id of the most recent request this page sent, if any. */
export function getLastTraceId(): string | undefined {
  return lastTraceId
}
