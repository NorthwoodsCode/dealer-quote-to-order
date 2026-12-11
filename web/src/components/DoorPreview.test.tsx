import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { DoorPreview } from './DoorPreview'

const defaults = {
  material: 'steel',
  slabWidth: '36',
  height: '80',
  handing: 'right',
  swing: 'inswing',
  glass: 'none',
  sidelites: 'none',
  sideliteWidth: 'none',
  transom: 'no',
  brickMold: 'yes',
}

describe('DoorPreview', () => {
  it('draws the default 36 x 80 steel door', () => {
    render(<DoorPreview selections={defaults} />)
    const slab = screen.getByTestId('preview-slab')
    expect(slab).toHaveAttribute('width', '108')
    expect(slab).toHaveAttribute('height', '240')
    expect(slab).toHaveAttribute('data-material', 'steel')
    expect(screen.getByTestId('preview-brickmold')).toBeInTheDocument()
    expect(screen.getByTestId('preview-handle')).toHaveAttribute('data-side', 'right')
    expect(screen.getByTestId('preview-swing')).toHaveAttribute('data-swing', 'inswing')
    expect(screen.queryByTestId('preview-glass')).not.toBeInTheDocument()
    expect(screen.queryByTestId('preview-transom')).not.toBeInTheDocument()
    expect(screen.queryByTestId('preview-sidelite-left')).not.toBeInTheDocument()
    expect(screen.getByText('Slab 36 in wide')).toBeInTheDocument()
    expect(screen.getByText('80 in high')).toBeInTheDocument()
  })

  it('draws fiberglass with full-lite glass, both sidelites and a transom', () => {
    render(
      <DoorPreview
        selections={{
          ...defaults,
          material: 'fiberglass',
          glass: 'fullLite',
          sidelites: 'both',
          sideliteWidth: '12',
          transom: 'yes',
          brickMold: 'no',
        }}
      />,
    )
    expect(screen.getByTestId('preview-slab')).toHaveAttribute('data-material', 'fiberglass')
    expect(screen.getByTestId('preview-glass')).toHaveAttribute('data-glass', 'fullLite')
    expect(screen.getByTestId('preview-glass')).toHaveAttribute('height', String(240 * 0.72))
    expect(screen.queryByTestId('preview-glass-pattern')).not.toBeInTheDocument()
    expect(screen.getByTestId('preview-sidelite-left-panel')).toHaveAttribute('width', '36')
    expect(screen.getByTestId('preview-sidelite-right-panel')).toHaveAttribute('width', '36')
    expect(screen.getByTestId('preview-transom')).toBeInTheDocument()
    expect(screen.queryByTestId('preview-brickmold')).not.toBeInTheDocument()
  })

  it('draws a 30 x 96 half-lite left-hand outswing door', () => {
    render(
      <DoorPreview
        selections={{
          ...defaults,
          slabWidth: '30',
          height: '96',
          glass: 'halfLite',
          handing: 'left',
          swing: 'outswing',
        }}
      />,
    )
    const slab = screen.getByTestId('preview-slab')
    expect(slab).toHaveAttribute('width', '90')
    expect(slab).toHaveAttribute('height', '288')
    expect(screen.getByTestId('preview-glass')).toHaveAttribute('data-glass', 'halfLite')
    expect(screen.getByTestId('preview-glass')).toHaveAttribute('height', String(288 * 0.36))
    expect(screen.getByTestId('preview-handle')).toHaveAttribute('data-side', 'left')
    expect(screen.getByTestId('preview-swing')).toHaveAttribute('data-swing', 'outswing')
    expect(screen.getByText('Outswing')).toBeInTheDocument()
  })

  it('adds a diamond pattern for decorative glass', () => {
    render(<DoorPreview selections={{ ...defaults, glass: 'decorative' }} />)
    expect(screen.getByTestId('preview-glass-pattern')).toBeInTheDocument()
  })
})
