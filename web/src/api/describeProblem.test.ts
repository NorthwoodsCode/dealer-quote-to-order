import { describe, expect, it } from 'vitest'
import { describeProblem } from './storefrontApi'

describe('describeProblem', () => {
  it('shows the title, the detail and the trace id of a problem', () => {
    expect(
      describeProblem({
        status: 503,
        data: { title: 'ERP unavailable', detail: 'The ERP did not answer.', traceId: 'abc123' },
      }),
    ).toBe('ERP unavailable: The ERP did not answer. Trace id: abc123')
  })

  it('shows the title alone when the problem has no detail and no trace id', () => {
    expect(describeProblem({ status: 400, data: { title: 'Bad request' } })).toBe('Bad request')
  })

  it('explains a failed fetch without inventing a trace id', () => {
    expect(describeProblem({ status: 'FETCH_ERROR', error: 'TypeError: failed' })).toBe(
      'The request failed. Check that the Api is running.',
    )
  })
})
