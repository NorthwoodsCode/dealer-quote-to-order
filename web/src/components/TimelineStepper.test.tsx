import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { TimelineStepper } from './TimelineStepper'

const at = '2026-12-01T12:00:00Z'

describe('TimelineStepper', () => {
  it('summarises a confirmation after a retry and marks the retried node', () => {
    const events = [
      { at, step: 'Received', message: 'in' },
      { at, step: 'DispatchPending', message: 'Attempt 1 of 5 failed' },
      { at, step: 'Confirm', message: 'ERP order CO000001 created' },
    ]
    render(<TimelineStepper events={events} status="Submitted" />)
    expect(screen.getByText('Confirmed by the ERP after 1 retry')).toBeInTheDocument()
    const nodes = screen.getByTestId('timeline-stepper')
    expect(nodes).toHaveAttribute('aria-hidden', 'true')
    expect(nodes.querySelectorAll('li')).toHaveLength(3)
    expect(nodes).toHaveTextContent('retried')
  })

  it('shows a dead-lettered order as failed with text, not colour alone', () => {
    const events = [
      { at, step: 'Received', message: 'in' },
      { at, step: 'DeadLettered', message: 'Gave up' },
    ]
    render(<TimelineStepper events={events} status="DeadLettered" />)
    expect(screen.getByText('The ERP did not take the order')).toBeInTheDocument()
    expect(screen.getByTestId('timeline-stepper')).toHaveTextContent('failed')
  })

  it('renders an unknown step generically and marks the last queued step current', () => {
    const events = [{ at, step: 'WarehouseHold', message: 'held' }]
    render(<TimelineStepper events={events} status="Queued" />)
    const nodes = screen.getByTestId('timeline-stepper')
    expect(nodes).toHaveTextContent('Warehouse hold')
    expect(nodes).toHaveTextContent('in progress')
    expect(screen.getByText('Waiting for the ERP; last step: Warehouse hold')).toBeInTheDocument()
  })

  it('renders nothing for an empty timeline', () => {
    const { container } = render(<TimelineStepper events={[]} status="Queued" />)
    expect(container).toBeEmptyDOMElement()
  })
})
