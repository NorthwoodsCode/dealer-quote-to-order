import styles from './PreviewBanner.module.css'

/** The banner text, verbatim from docs/PREVIEW_MODE.md. */
export const PREVIEW_BANNER_TEXT =
  'Preview: runs entirely in your browser. ERP, order queue and agent tools are simulated or absent. Full version: see README.'

/** Tells every visitor of a preview build what it is and what it is not. */
export function PreviewBanner() {
  return (
    <p className={styles.banner} role="status">
      {PREVIEW_BANNER_TEXT}
    </p>
  )
}
