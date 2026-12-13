import styles from './FlowStrip.module.css'

const steps = ['Configure', 'Price', 'Cart', 'Order', 'ERP (simulated)']

/** The order's path through the demo, as a numbered list with a drawn arrow between the steps. */
export function FlowStrip() {
  return (
    <ol className={styles.strip} aria-label="Order flow">
      {steps.map((step, index) => (
        <li key={step} className={styles.step}>
          <span className={styles.label}>{step}</span>
          {index < steps.length - 1 && (
            <svg
              className={styles.connector}
              viewBox="0 0 32 12"
              width="32"
              height="12"
              aria-hidden="true"
              focusable="false"
            >
              <path
                d="M1 6h27M23 1.5L29 6l-6 4.5"
                fill="none"
                stroke="currentColor"
                strokeWidth="1.6"
                strokeLinecap="round"
                strokeLinejoin="round"
              />
            </svg>
          )}
        </li>
      ))}
    </ol>
  )
}
