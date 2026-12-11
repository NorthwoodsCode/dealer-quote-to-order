/** What a backend answers: an HTTP-style status and, when there is one, a JSON body. */
export interface BackendResponse {
  status: number
  body?: unknown
}

/** The HTTP verbs the storefront contract uses. */
export type BackendMethod = 'GET' | 'POST' | 'PATCH' | 'DELETE'

/**
 * Where the storefront gets its data. Full mode sends HTTP requests to the Api; preview mode
 * answers from the browser itself. Both speak the storefront contract, so pages do not change.
 */
export interface Backend {
  /**
   * Answers one contract request.
   * @param method The HTTP verb.
   * @param path The contract path without a leading slash, query string included.
   * @param body The JSON body, as a value (not yet serialized).
   * @param headers Extra request headers, such as `Idempotency-Key`.
   * @returns The status and body; a status of 400 or more carries a problem body.
   * @throws When no answer could be produced at all (for example the network is down).
   */
  request(
    method: BackendMethod,
    path: string,
    body?: unknown,
    headers?: Record<string, string>,
  ): Promise<BackendResponse>
}
