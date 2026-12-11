import styles from './DoorPreview.module.css'

/** Pixels per inch in the preview drawing. */
const SCALE = 3
const VIEW_WIDTH = 360
const VIEW_HEIGHT = 430
const GROUND_Y = 380
const MULLION_IN = 1.25
const TRANSOM_IN = 14
const BRICK_MOLD_PX = 4

const MATERIAL_FILL: Record<string, string> = { steel: '#8d9aa5', fiberglass: '#c9a97a' }
const GLASS_FILL = '#cfe8f3'

function inches(value: string | undefined, fallback: number): number {
  const parsed = Number(value)
  return Number.isFinite(parsed) && parsed > 0 ? parsed : fallback
}

/** Parametric elevation of the configured door, drawn from the selections alone. */
export function DoorPreview({ selections }: { selections: Record<string, string> }) {
  const slabIn = inches(selections.slabWidth, 36)
  const heightIn = inches(selections.height, 80)
  const hasLeft = selections.sidelites === 'left' || selections.sidelites === 'both'
  const hasRight = selections.sidelites === 'right' || selections.sidelites === 'both'
  const sideIn = hasLeft || hasRight ? inches(selections.sideliteWidth, 12) : 0
  const hasTransom = selections.transom === 'yes'
  const glass = selections.glass ?? 'none'
  const swing = selections.swing === 'outswing' ? 'outswing' : 'inswing'
  const handing = selections.handing === 'left' ? 'left' : 'right'

  const slabW = slabIn * SCALE
  const slabH = heightIn * SCALE
  const sideW = sideIn * SCALE
  const mullion = MULLION_IN * SCALE
  const leftSpan = hasLeft ? sideW + mullion : 0
  const rightSpan = hasRight ? sideW + mullion : 0
  const totalW = leftSpan + slabW + rightSpan
  const x0 = (VIEW_WIDTH - totalW) / 2
  const slabX = x0 + leftSpan
  const slabY = GROUND_Y - slabH
  const transomH = hasTransom ? TRANSOM_IN * SCALE : 0
  const topY = slabY - transomH
  const fill = MATERIAL_FILL[selections.material ?? ''] ?? MATERIAL_FILL.steel

  const glassX = slabX + slabW * 0.2
  const glassW = slabW * 0.6
  const glassY = slabY + slabH * 0.08
  const glassH = glass === 'halfLite' ? slabH * 0.36 : slabH * 0.72
  const diamondCx = glassX + glassW / 2
  const diamondCy = glassY + glassH / 2

  const handleX = handing === 'right' ? slabX + slabW - 8 : slabX + 8
  const handleY = GROUND_Y - 36 * SCALE

  function sidelite(side: 'left' | 'right', x: number) {
    return (
      <g data-testid={`preview-sidelite-${side}`} data-width-in={sideIn}>
        <rect
          x={x}
          y={slabY}
          width={sideW}
          height={slabH}
          fill={fill}
          stroke="#2f3a33"
          data-testid={`preview-sidelite-${side}-panel`}
        />
        <rect
          x={x + sideW * 0.15}
          y={slabY + slabH * 0.08}
          width={sideW * 0.7}
          height={slabH * 0.72}
          fill={GLASS_FILL}
          stroke="#2f3a33"
        />
      </g>
    )
  }

  return (
    <svg
      className={styles.preview}
      viewBox={`0 0 ${VIEW_WIDTH} ${VIEW_HEIGHT}`}
      role="img"
      aria-label="Door preview"
      data-testid="door-preview"
    >
      {selections.brickMold === 'yes' && (
        <rect
          data-testid="preview-brickmold"
          x={x0 - BRICK_MOLD_PX}
          y={topY - BRICK_MOLD_PX}
          width={totalW + BRICK_MOLD_PX * 2}
          height={GROUND_Y - topY + BRICK_MOLD_PX}
          fill="none"
          stroke="#6b5a3c"
          strokeWidth={BRICK_MOLD_PX}
        />
      )}
      {hasTransom && (
        <rect
          data-testid="preview-transom"
          x={x0}
          y={topY}
          width={totalW}
          height={transomH}
          fill={GLASS_FILL}
          stroke="#2f3a33"
        />
      )}
      {hasLeft && sidelite('left', x0)}
      <rect
        data-testid="preview-slab"
        data-material={selections.material}
        x={slabX}
        y={slabY}
        width={slabW}
        height={slabH}
        fill={fill}
        stroke="#2f3a33"
        strokeWidth={2}
      />
      {glass !== 'none' && (
        <rect
          data-testid="preview-glass"
          data-glass={glass}
          x={glassX}
          y={glassY}
          width={glassW}
          height={glassH}
          fill={GLASS_FILL}
          stroke="#2f3a33"
        />
      )}
      {glass === 'decorative' && (
        <path
          data-testid="preview-glass-pattern"
          d={`M${diamondCx} ${glassY} L${glassX + glassW} ${diamondCy} L${diamondCx} ${glassY + glassH} L${glassX} ${diamondCy} Z`}
          fill="none"
          stroke="#2f3a33"
        />
      )}
      {hasRight && sidelite('right', slabX + slabW + mullion)}
      <circle
        data-testid="preview-handle"
        data-side={handing}
        cx={handleX}
        cy={handleY}
        r={5}
        fill="#e8e8e8"
        stroke="#2f3a33"
      />
      <text x={x0 + totalW / 2} y={GROUND_Y + 16} textAnchor="middle" className={styles.label}>
        {`Slab ${slabIn} in wide`}
      </text>
      <text
        x={x0 - 12}
        y={slabY + slabH / 2}
        textAnchor="middle"
        className={styles.label}
        transform={`rotate(-90 ${x0 - 12} ${slabY + slabH / 2})`}
      >
        {`${heightIn} in high`}
      </text>
      <g data-testid="preview-swing" data-swing={swing}>
        <path
          d={
            swing === 'outswing'
              ? 'M30 408 L30 428 M24 422 L30 428 L36 422'
              : 'M30 428 L30 408 M24 414 L30 408 L36 414'
          }
          fill="none"
          stroke="#2f3a33"
          strokeWidth={2}
        />
        <text x={44} y={422} className={styles.label}>
          {swing === 'outswing' ? 'Outswing' : 'Inswing'}
        </text>
      </g>
    </svg>
  )
}
