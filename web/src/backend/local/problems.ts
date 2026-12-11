import type { BackendResponse } from '../Backend'

/** A problem document with the same shape the Api sends. */
export interface ProblemBody {
  type?: string
  title: string
  status: number
  detail?: string
  traceId: string
  errors?: Record<string, string[]>
}

/** Thrown inside a route handler to answer with a problem instead of a result. */
export class ProblemError extends Error {
  readonly response: BackendResponse

  constructor(body: ProblemBody) {
    super(body.detail ?? body.title)
    this.response = { status: body.status, body }
  }
}

const TRACE_ID = 'preview'

/** 401: nobody is signed in. */
export function unauthorized(): ProblemError {
  return new ProblemError({
    type: 'https://tools.ietf.org/html/rfc9110#section-15.5.2',
    title: 'Unauthorized',
    status: 401,
    traceId: TRACE_ID,
  })
}

/** 403: signed in, but not allowed. */
export function forbidden(detail: string): ProblemError {
  return new ProblemError({
    type: 'https://tools.ietf.org/html/rfc9110#section-15.5.4',
    title: 'Forbidden',
    status: 403,
    detail,
    traceId: TRACE_ID,
  })
}

/** 404 for a resource that does not exist; the title can match the Api's wording for the route. */
export function notFound(detail: string, title = 'Not found'): ProblemError {
  return new ProblemError({
    type: 'https://tools.ietf.org/html/rfc9110#section-15.5.5',
    title,
    status: 404,
    detail,
    traceId: TRACE_ID,
  })
}

/** 400 with field errors. */
export function invalid(errors: Record<string, string[]>): ProblemError {
  return new ProblemError({
    type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
    title: 'One or more validation errors occurred.',
    status: 400,
    errors,
    traceId: TRACE_ID,
  })
}

/** 400 with one error under one key. */
export function invalidField(key: string, message: string): ProblemError {
  return invalid({ [key]: [message] })
}

/** 503: the in-browser rules engine could not be loaded or failed. */
export function rulesUnavailable(detail: string): ProblemError {
  return new ProblemError({
    type: 'https://tools.ietf.org/html/rfc9110#section-15.6.4',
    title: 'Rules engine unavailable',
    status: 503,
    detail,
    traceId: TRACE_ID,
  })
}
