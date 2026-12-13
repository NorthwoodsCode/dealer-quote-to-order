import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { ErrorPanel } from './ErrorPanel'

const problem = {
  status: 503,
  data: { title: 'ERP unavailable', detail: 'The read timed out.', traceId: 'abc123def456' },
}

describe('ErrorPanel', () => {
  it('shows the problem sentence and the trace id as an alert', () => {
    render(<ErrorPanel error={problem} />)
    const alert = screen.getByRole('alert')
    expect(alert).toHaveTextContent('ERP unavailable: The read timed out.')
    expect(alert).toHaveTextContent('Trace id abc123def456')
  })

  it('copies the trace id to the clipboard and says so', async () => {
    const user = userEvent.setup()
    render(<ErrorPanel error={problem} />)
    await user.click(screen.getByRole('button', { name: 'Copy trace id' }))
    expect(await navigator.clipboard.readText()).toBe('abc123def456')
    expect(screen.getByRole('button', { name: 'Copied' })).toBeInTheDocument()
  })

  it('falls back to the generic sentence with no trace line when the Api sent no problem', () => {
    render(<ErrorPanel error={{ status: 'FETCH_ERROR', error: 'refused' }} />)
    expect(screen.getByRole('alert')).toHaveTextContent(
      'The request failed. Check that the Api is running.',
    )
    expect(screen.queryByRole('button')).toBeNull()
  })

  it('puts the lead in front of the problem sentence', () => {
    render(<ErrorPanel lead="Price unavailable." error={problem} />)
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Price unavailable. ERP unavailable: The read timed out.',
    )
  })

  it('renders extra content, such as a retry action, inside the panel', () => {
    render(
      <ErrorPanel error={problem}>
        <button type="button">Try again</button>
      </ErrorPanel>,
    )
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})
