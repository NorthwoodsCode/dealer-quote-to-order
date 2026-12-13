import { render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { FlowStrip } from './FlowStrip'

describe('FlowStrip', () => {
  it('lists the five steps in order and hides the connectors', () => {
    const { container } = render(<FlowStrip />)
    const list = screen.getByRole('list', { name: 'Order flow' })
    const items = within(list).getAllByRole('listitem')
    expect(items.map((item) => item.textContent)).toEqual([
      'Configure',
      'Price',
      'Cart',
      'Order',
      'ERP (simulated)',
    ])
    const connectors = container.querySelectorAll('svg')
    expect(connectors).toHaveLength(4)
    connectors.forEach((svg) => expect(svg).toHaveAttribute('aria-hidden', 'true'))
  })
})
