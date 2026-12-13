import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { CategoryGlyph } from './CategoryGlyph'

describe('CategoryGlyph', () => {
  it.each([
    ['entryDoors', 'door'],
    ['trim', 'trim'],
    ['accessories', 'hardware'],
    ['sealant', 'sealant'],
    ['siding', 'panel'],
    ['unknown', 'generic'],
  ])('draws the %s category as %s and hides it from assistive technology', (category, shape) => {
    const { container } = render(<CategoryGlyph category={category} />)
    const svg = container.querySelector('svg')
    expect(svg).toHaveAttribute('aria-hidden', 'true')
    expect(svg).toHaveAttribute('data-shape', shape)
  })
})
