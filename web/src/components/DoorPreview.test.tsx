import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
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

function liteHeight(): number {
  const ys = (screen.getByTestId('preview-glass').getAttribute('points') ?? '')
    .split(' ')
    .map((pair) => Number(pair.split(',')[1]))
  return Math.max(...ys) - Math.min(...ys)
}

describe('DoorPreview', () => {
  it('draws the default 36 x 80 steel door', () => {
    render(<DoorPreview selections={defaults} />)
    const slab = screen.getByTestId('preview-slab')
    expect(slab).toHaveAttribute('data-width-in', '36')
    expect(slab).toHaveAttribute('data-height-in', '80')
    expect(slab).toHaveAttribute('points', '126,140 234,140 234,380 126,380')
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
    expect(liteHeight()).toBeCloseTo(240 * 0.72)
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
    expect(slab).toHaveAttribute('data-width-in', '30')
    expect(slab).toHaveAttribute('data-height-in', '96')
    expect(screen.getByTestId('preview-glass')).toHaveAttribute('data-glass', 'halfLite')
    expect(liteHeight()).toBeCloseTo(288 * 0.36)
    expect(screen.getByTestId('preview-handle')).toHaveAttribute('data-side', 'left')
    expect(screen.getByTestId('preview-swing')).toHaveAttribute('data-swing', 'outswing')
    expect(screen.getByText('Outswing')).toBeInTheDocument()
  })

  it('adds a diamond pattern for decorative glass', () => {
    render(<DoorPreview selections={{ ...defaults, glass: 'decorative' }} />)
    expect(screen.getByTestId('preview-glass-pattern')).toBeInTheDocument()
  })

  it('swings the leaf open and closed with a pressed toggle', async () => {
    const user = userEvent.setup()
    render(<DoorPreview selections={defaults} />)
    const before = screen.getByTestId('preview-slab').getAttribute('points')
    const toggle = screen.getByRole('button', { name: 'Open door' })
    expect(toggle).toHaveAttribute('aria-pressed', 'false')
    await user.click(toggle)
    const pressed = screen.getByRole('button', { name: 'Close door' })
    expect(pressed).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByTestId('preview-slab').getAttribute('points')).not.toBe(before)
    expect(screen.getByTestId('door-preview')).toHaveAccessibleDescription(/open at 90 degrees/)
    await user.click(pressed)
    expect(screen.getByRole('button', { name: 'Open door' })).toHaveAttribute(
      'aria-pressed',
      'false',
    )
    expect(screen.getByTestId('preview-slab').getAttribute('points')).toBe(before)
  })

  it('draws three hinge knuckles and a finish on the leaf', () => {
    render(<DoorPreview selections={{ ...defaults, finish: 'painted' }} />)
    expect(screen.getAllByTestId('preview-knuckle')).toHaveLength(3)
    expect(screen.getByTestId('preview-slab')).toHaveAttribute('data-finish', 'painted')
  })

  it('shows the fire plate only with the 20-minute rating', () => {
    const { rerender } = render(<DoorPreview selections={defaults} />)
    expect(screen.queryByTestId('preview-fire-plate')).not.toBeInTheDocument()
    rerender(<DoorPreview selections={{ ...defaults, fireRating: '20min' }} />)
    expect(screen.getByTestId('preview-fire-plate')).toHaveTextContent('20 MIN')
    expect(screen.getByTestId('door-preview')).toHaveAccessibleDescription(/20-minute fire label/)
  })

  it('draws two leaves for the double option', () => {
    render(<DoorPreview selections={{ ...defaults, bore: 'double' }} />)
    expect(screen.getByTestId('preview-slab')).toBeInTheDocument()
    expect(screen.getByTestId('preview-slab-2')).toBeInTheDocument()
    expect(screen.getByTestId('preview-handle-2')).toBeInTheDocument()
    expect(screen.getAllByTestId('preview-knuckle')).toHaveLength(3)
    expect(screen.getAllByTestId('preview-knuckle-2')).toHaveLength(3)
  })
})
