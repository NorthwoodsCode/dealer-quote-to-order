import styles from './CategoryGlyph.module.css'

type Shape = 'door' | 'trim' | 'hardware' | 'sealant' | 'panel' | 'generic'

const shapeOf: Record<string, Shape> = {
  entryDoors: 'door',
  trim: 'trim',
  accessories: 'hardware',
  sealant: 'sealant',
  siding: 'panel',
}

function paths(shape: Shape) {
  switch (shape) {
    case 'door':
      return (
        <>
          <rect x="9" y="4" width="22" height="32" rx="1.5" />
          <rect x="13" y="8" width="6" height="10" />
          <rect x="21" y="8" width="6" height="10" />
          <rect x="13" y="21" width="14" height="11" />
          <circle cx="28" cy="22" r="1" />
        </>
      )
    case 'trim':
      return (
        <>
          <path d="M5 14h30v6H5z" />
          <path d="M5 20h30v3H5z" />
          <path d="M5 27h30" />
        </>
      )
    case 'hardware':
      return (
        <>
          <circle cx="20" cy="14" r="7" />
          <path d="M20 21v13" />
          <path d="M20 28h5M20 33h4" />
        </>
      )
    case 'sealant':
      return (
        <>
          <path d="M14 6h12v6H14z" />
          <path d="M12 12h16v18H12z" />
          <path d="M20 30v5" />
          <path d="M16 20h8" />
        </>
      )
    case 'panel':
      return (
        <>
          <rect x="6" y="8" width="28" height="24" rx="1.5" />
          <path d="M6 14h28M6 20h28M6 26h28" />
        </>
      )
    case 'generic':
      return (
        <>
          <path d="M20 5l14 7.5v15L20 35 6 27.5v-15z" />
          <path d="M6 12.5L20 20l14-7.5M20 20v15" />
        </>
      )
  }
}

/** One simple line drawing per category; the category name always sits beside it as text. */
export function CategoryGlyph({ category }: { category: string }) {
  const shape = shapeOf[category] ?? 'generic'
  return (
    <svg
      className={styles.glyph}
      viewBox="0 0 40 40"
      width="40"
      height="40"
      aria-hidden="true"
      focusable="false"
      data-shape={shape}
    >
      <g fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round">
        {paths(shape)}
      </g>
    </svg>
  )
}
