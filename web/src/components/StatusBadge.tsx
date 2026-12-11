import type { OrderStatus } from '../api/storefrontApi'
import styles from './StatusBadge.module.css'

/** A coloured badge for an order status. */
export function StatusBadge({ status }: { status: OrderStatus }) {
  return <span className={`${styles.badge} ${styles[status]}`}>{status}</span>
}
