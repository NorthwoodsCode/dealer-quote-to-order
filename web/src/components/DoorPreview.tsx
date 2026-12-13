import { useEffect, useId, useRef, useState } from 'react'
import { doorModel, pointsAttribute, type Leaf } from './doorModel'
import styles from './DoorPreview.module.css'

/** Pixels per inch in the preview drawing. */
const SCALE = 3
const VIEW_WIDTH = 360
const VIEW_HEIGHT = 430
const GROUND_Y = 380
const MULLION_IN = 1.25
const TRANSOM_IN = 14
const BRICK_MOLD_PX = 4
/** Open angle in degrees: short of 90, so the leaf face still shows in perspective. */
const OPEN_ANGLE = 65
/** How long the swing takes, in milliseconds. */
const SWING_MS = 450

function inches(value: string | undefined, fallback: number): number {
  const parsed = Number(value)
  return Number.isFinite(parsed) && parsed > 0 ? parsed : fallback
}

const FINISH_WORDS: Record<string, string> = {
  primed: 'primed',
  painted: 'painted',
  stained: 'stained',
}

const GLASS_WORDS: Record<string, string> = {
  none: 'no glass',
  halfLite: 'a half-lite glass insert',
  fullLite: 'a full-lite glass insert',
  decorative: 'a decorative glass insert',
}

/** Parametric elevation of the configured door, drawn from the selections alone. */
export function DoorPreview({ selections }: { selections: Record<string, string> }) {
  const [angle, setAngle] = useState(0)
  const [target, setTarget] = useState(0)
  const open = target === OPEN_ANGLE
  const angleRef = useRef(0)
  const frameRef = useRef(0)
  useEffect(() => () => cancelAnimationFrame(frameRef.current), [])

  // Swing over a few frames; one jump under reduced motion or where frames are not available.
  function toggle() {
    const next = open ? 0 : OPEN_ANGLE
    setTarget(next)
    cancelAnimationFrame(frameRef.current)
    const reduced =
      typeof window.matchMedia !== 'function' ||
      window.matchMedia('(prefers-reduced-motion: reduce)').matches
    if (reduced || typeof requestAnimationFrame !== 'function') {
      angleRef.current = next
      setAngle(next)
      return
    }
    const from = angleRef.current
    const start = performance.now()
    const step = (now: number) => {
      const t = Math.min(1, (now - start) / SWING_MS)
      const eased = 1 - (1 - t) ** 3
      const current = from + (next - from) * eased
      angleRef.current = current
      setAngle(current)
      if (t < 1) frameRef.current = requestAnimationFrame(step)
    }
    frameRef.current = requestAnimationFrame(step)
  }
  const descId = useId()
  const slabIn = inches(selections.slabWidth, 36)
  const heightIn = inches(selections.height, 80)
  const hasLeft = selections.sidelites === 'left' || selections.sidelites === 'both'
  const hasRight = selections.sidelites === 'right' || selections.sidelites === 'both'
  const sideIn = hasLeft || hasRight ? inches(selections.sideliteWidth, 12) : 0
  const hasTransom = selections.transom === 'yes'
  const glass = selections.glass ?? 'none'
  const swing = selections.swing === 'outswing' ? 'outswing' : 'inswing'
  const handing = selections.handing === 'left' ? 'left' : 'right'
  const finish = selections.finish ?? 'primed'
  const fire = selections.fireRating === '20min'
  const deadbolt = selections.bore === 'double'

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

  const { leaves } = doorModel({
    handing,
    swing,
    angle,
    slabWidth: slabW,
    slabHeight: slabH,
    originX: slabX,
    groundY: GROUND_Y,
  })

  const liteTop = 0.92
  const liteBottom = glass === 'halfLite' ? liteTop - 0.36 : liteTop - 0.72

  function sidelite(side: 'left' | 'right', x: number) {
    return (
      <g data-testid={`preview-sidelite-${side}`} data-width-in={sideIn}>
        <rect
          className={styles.panel}
          x={x}
          y={slabY}
          width={sideW}
          height={slabH}
          data-testid={`preview-sidelite-${side}-panel`}
        />
        <rect
          className={styles.glass}
          x={x + sideW * 0.15}
          y={slabY + slabH * 0.08}
          width={sideW * 0.7}
          height={slabH * 0.72}
        />
      </g>
    )
  }

  function drawLeaf(leaf: Leaf) {
    const lite = leaf.face(0.2, 0.8, liteBottom, liteTop)
    const plate = leaf.face(0.05, 0.28, 0.56, 0.64)
    const plateCenter = {
      x: (plate[0].x + plate[2].x) / 2,
      y: (plate[0].y + plate[2].y) / 2,
    }
    const diamond = [
      { x: (lite[0].x + lite[1].x) / 2, y: (lite[0].y + lite[1].y) / 2 },
      { x: (lite[1].x + lite[2].x) / 2, y: (lite[1].y + lite[2].y) / 2 },
      { x: (lite[2].x + lite[3].x) / 2, y: (lite[2].y + lite[3].y) / 2 },
      { x: (lite[3].x + lite[0].x) / 2, y: (lite[3].y + lite[0].y) / 2 },
    ]
    const latchSide = leaf.hingeSide === 'left' ? 'right' : 'left'
    return (
      <g>
        <polygon
          className={styles.leaf}
          data-testid="preview-slab"
          data-material={selections.material}
          data-finish={finish}
          data-width-in={slabIn}
          data-height-in={heightIn}
          points={pointsAttribute(leaf.points)}
        />
        {glass !== 'none' && (
          <polygon
            className={styles.glass}
            data-testid="preview-glass"
            data-glass={glass}
            points={pointsAttribute(lite)}
          />
        )}
        {glass === 'decorative' && (
          <polygon
            className={styles.line}
            data-testid="preview-glass-pattern"
            points={pointsAttribute(diamond)}
          />
        )}
        {fire && (
          <g data-testid="preview-fire-plate">
            <polygon className={styles.plate} points={pointsAttribute(plate)} />
            {!open && (
              <text
                className={styles.plateText}
                x={plateCenter.x}
                y={plateCenter.y}
                textAnchor="middle"
                dominantBaseline="central"
              >
                20 MIN
              </text>
            )}
          </g>
        )}
        {leaf.knuckles.map((k, i) => (
          <rect
            key={i}
            className={styles.knuckle}
            data-testid="preview-knuckle"
            x={k.x - 2}
            y={k.y - 5}
            width={4}
            height={10}
          />
        ))}
        <circle
          className={styles.handle}
          data-testid="preview-handle"
          data-side={latchSide}
          cx={leaf.handle.x}
          cy={leaf.handle.y}
          r={5 * leaf.handleScale}
        />
        {deadbolt && (
          <circle
            className={styles.handle}
            data-testid="preview-deadbolt"
            cx={leaf.handle.x}
            cy={leaf.handle.y - 14 * leaf.handleScale}
            r={3 * leaf.handleScale}
          />
        )}
      </g>
    )
  }

  const description =
    `${slabIn} inch by ${heightIn} inch ${selections.material ?? 'steel'} door, ` +
    `${handing}-hand ${swing}, ${deadbolt ? 'double bore with a deadbolt, ' : ''}` +
    `${FINISH_WORDS[finish] ?? finish}, ` +
    `${GLASS_WORDS[glass] ?? glass}` +
    `${fire ? ', 20-minute fire label near the hinge edge' : ''}` +
    `${hasLeft || hasRight ? `, sidelites ${selections.sidelites}` : ''}` +
    `${hasTransom ? ', with a transom' : ''}. The door is drawn ${open ? 'swung open' : 'closed'}.`

  return (
    <div className={styles.wrap}>
      <svg
        className={styles.preview}
        viewBox={`0 0 ${VIEW_WIDTH} ${VIEW_HEIGHT}`}
        role="img"
        aria-label="Door preview"
        aria-describedby={descId}
        data-testid="door-preview"
      >
        <title>Door preview</title>
        <desc id={descId}>{description}</desc>
        {selections.brickMold === 'yes' && (
          <rect
            className={styles.line}
            data-testid="preview-brickmold"
            x={x0 - BRICK_MOLD_PX}
            y={topY - BRICK_MOLD_PX}
            width={totalW + BRICK_MOLD_PX * 2}
            height={GROUND_Y - topY + BRICK_MOLD_PX}
            strokeWidth={BRICK_MOLD_PX}
          />
        )}
        {hasTransom && (
          <rect
            className={styles.glass}
            data-testid="preview-transom"
            x={x0}
            y={topY}
            width={totalW}
            height={transomH}
          />
        )}
        {hasLeft && sidelite('left', x0)}
        {hasRight && sidelite('right', slabX + slabW + mullion)}
        {leaves.map(drawLeaf)}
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
            className={styles.line}
            d={
              swing === 'outswing'
                ? 'M30 408 L30 428 M24 422 L30 428 L36 422'
                : 'M30 428 L30 408 M24 414 L30 408 L36 414'
            }
            strokeWidth={2}
          />
          <text x={44} y={422} className={styles.label}>
            {swing === 'outswing' ? 'Outswing' : 'Inswing'}
          </text>
        </g>
      </svg>
      <button type="button" className={styles.toggle} aria-pressed={open} onClick={toggle}>
        {open ? 'Close door' : 'Open door'}
      </button>
    </div>
  )
}
