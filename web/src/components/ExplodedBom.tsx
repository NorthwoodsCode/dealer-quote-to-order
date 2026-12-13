import type { ReactNode } from 'react'
import { type PartKind, partKind } from './doorModel'
import styles from './ExplodedBom.module.css'

export interface BomPart {
  sku: string
  description: string
  qty: number
}

const CELL_WIDTH = 96
const CELL_HEIGHT = 120
const COLUMNS = 4

function shape(kind: PartKind, sku: string): ReactNode {
  switch (kind) {
    case 'slab':
      return <rect x={26} y={8} width={44} height={84} rx={2} />
    case 'frame':
      return <path d="M24 92 V10 H72 V92 M32 92 V18 H64 V92" />
    case 'hinges':
      return (
        <>
          <rect x={44} y={14} width={8} height={18} />
          <rect x={44} y={42} width={8} height={18} />
          <rect x={44} y={70} width={8} height={18} />
        </>
      )
    case 'handle':
      return (
        <>
          <circle cx={48} cy={50} r={9} />
          <rect x={48} y={46} width={26} height={8} rx={3} />
        </>
      )
    case 'fire':
      return <rect x={26} y={38} width={44} height={24} rx={2} />
    case 'glass':
      return (
        <>
          <rect x={26} y={18} width={44} height={64} />
          <path d="M26 82 L70 18" />
        </>
      )
    case 'weatherstrip':
      return <rect x={18} y={46} width={60} height={6} rx={2} />
    case 'generic':
      return (
        <>
          <rect x={20} y={30} width={56} height={40} rx={3} />
          <text x={48} y={54} textAnchor="middle" className={styles.partText}>
            {sku}
          </text>
        </>
      )
  }
}

/** The configured door's parts spread apart, each tagged with its SKU from the BOM. */
export function ExplodedBom({ bom, activeSku }: { bom: BomPart[]; activeSku: string | null }) {
  const rows = Math.max(1, Math.ceil(bom.length / COLUMNS))
  const columns = Math.min(COLUMNS, Math.max(1, bom.length))
  const summary = bom.map((line) => `${line.sku} (${line.description})`).join(', ')
  return (
    <figure className={styles.figure}>
      <svg
        className={styles.svg}
        viewBox={`0 0 ${columns * CELL_WIDTH} ${rows * CELL_HEIGHT}`}
        role="img"
        aria-label="Exploded view of the door parts"
      >
        <title>Exploded view of the door parts</title>
        <desc>{`Parts: ${summary}.`}</desc>
        {bom.map((line, index) => {
          const kind = partKind(line.sku)
          const x = (index % COLUMNS) * CELL_WIDTH
          const y = Math.floor(index / COLUMNS) * CELL_HEIGHT
          return (
            <g
              key={line.sku}
              className={styles.part}
              data-testid={`exploded-part-${line.sku}`}
              data-kind={kind}
              data-active={line.sku === activeSku}
              transform={`translate(${x} ${y})`}
            >
              {shape(kind, line.sku)}
              <text x={48} y={110} textAnchor="middle" className={styles.partText}>
                {line.sku}
              </text>
            </g>
          )
        })}
      </svg>
      <figcaption className={styles.caption} aria-live="polite">
        {activeSku
          ? `Part: ${activeSku}`
          : 'Hover or focus a bill of materials row to find its part.'}
      </figcaption>
    </figure>
  )
}
