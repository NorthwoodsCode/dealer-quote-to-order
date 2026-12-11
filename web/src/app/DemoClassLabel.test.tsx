import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { DemoClassLabel } from './DemoClassLabel'

describe('DemoClassLabel', () => {
  it('renders nothing for real pages', () => {
    const { container } = render(<DemoClassLabel demoClass="real" />)
    expect(container).toBeEmptyDOMElement()
  })

  it('renders the Simulated badge for simulated pages', () => {
    render(<DemoClassLabel demoClass="simulated" />)
    expect(screen.getByText('Simulated')).toBeInTheDocument()
  })

  it('renders the concept ribbon for concept pages', () => {
    render(<DemoClassLabel demoClass="concept" />)
    expect(screen.getByText('Concept: not implemented')).toBeInTheDocument()
  })
})
