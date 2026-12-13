import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Skeleton } from './Skeleton'

describe('Skeleton', () => {
  it('is hidden from assistive technology, carries no text and takes its size', () => {
    const { container } = render(<Skeleton height="2rem" width="50%" />)
    const block = container.firstElementChild as HTMLElement
    expect(block).toHaveAttribute('aria-hidden', 'true')
    expect(block).toBeEmptyDOMElement()
    expect(block.style.height).toBe('2rem')
    expect(block.style.width).toBe('50%')
  })
})
