import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { partKind } from './doorModel'
import { ExplodedBom } from './ExplodedBom'

const bom = [
  { sku: 'SLAB-ST-36-80', description: 'Steel slab', qty: 1 },
  { sku: 'FRAME-4916', description: 'Frame', qty: 1 },
  { sku: 'HINGE-STD-3', description: 'Hinges', qty: 1 },
  { sku: 'BORE-SGL', description: 'Bore', qty: 1 },
  { sku: 'GLS-HALF', description: 'Glass', qty: 1 },
  { sku: 'FIRE-20-KIT', description: 'Fire kit', qty: 1 },
  { sku: 'WSTRIP-SET', description: 'Weatherstrip', qty: 1 },
  { sku: 'SILL-ADJ', description: 'Sill', qty: 1 },
]

describe('partKind', () => {
  it('maps the door SKUs to their parts and everything else to a generic box', () => {
    expect(bom.map((line) => partKind(line.sku))).toEqual([
      'slab',
      'frame',
      'hinges',
      'handle',
      'glass',
      'fire',
      'weatherstrip',
      'generic',
    ])
  })
})

describe('ExplodedBom', () => {
  it('draws every BOM line with its SKU and a generic box for unmapped SKUs', () => {
    render(<ExplodedBom bom={bom} activeSku={null} />)
    expect(screen.getByTestId('exploded-part-SLAB-ST-36-80')).toHaveAttribute('data-kind', 'slab')
    expect(screen.getByTestId('exploded-part-SILL-ADJ')).toHaveAttribute('data-kind', 'generic')
    expect(screen.getAllByText('SILL-ADJ')).toHaveLength(2)
    expect(screen.getByRole('img', { name: 'Exploded view of the door parts' })).toBeInTheDocument()
    expect(screen.getByText(/Hover or focus a bill of materials row/)).toBeInTheDocument()
  })

  it('highlights the active part and names it in a caption', () => {
    render(<ExplodedBom bom={bom} activeSku="HINGE-STD-3" />)
    expect(screen.getByTestId('exploded-part-HINGE-STD-3')).toHaveAttribute('data-active', 'true')
    expect(screen.getByTestId('exploded-part-SLAB-ST-36-80')).toHaveAttribute(
      'data-active',
      'false',
    )
    expect(screen.getByText('Part: HINGE-STD-3')).toBeInTheDocument()
  })
})
