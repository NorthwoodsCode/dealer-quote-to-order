import styles from './ErpTag.module.css'

/** Marks a value that comes from the ERP stand-in. */
export function ErpTag() {
  return <span className={styles.tag}>ERP: simulated</span>
}
