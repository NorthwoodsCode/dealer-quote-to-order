import styles from './Skeleton.module.css'

/** A grey placeholder block with no text; the region that holds it carries aria-busy. */
export function Skeleton({ height = '1rem', width = '100%' }: { height?: string; width?: string }) {
  return <span className={styles.block} style={{ height, width }} aria-hidden="true" />
}
