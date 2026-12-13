import type { Order } from '../api/storefrontApi'
import styles from './TimelineStepper.module.css'

type Event = Order['timeline'][number]
type NodeState = 'done' | 'current' | 'failed' | 'retried'

const RETRY_STEPS = new Set(['DispatchPending', 'NaiveRetry'])
const FAILED_STEPS = new Set(['DeadLettered'])

const STATE_MARK: Record<NodeState, string> = {
  done: '✓',
  current: '…',
  failed: '✕',
  retried: '↻',
}

const STATE_WORD: Record<NodeState, string> = {
  done: 'done',
  current: 'in progress',
  failed: 'failed',
  retried: 'retried',
}

/** Splits CamelCase step names ("AddBatchHead") into words; unknown names read the same way. */
function stepLabel(step: string): string {
  const spaced = step.replace(/([a-z0-9])([A-Z])/g, '$1 $2')
  return spaced.charAt(0).toUpperCase() + spaced.slice(1).toLowerCase()
}

function stateOf(event: Event, isLast: boolean, orderStatus: Order['status']): NodeState {
  if (FAILED_STEPS.has(event.step)) return 'failed'
  if (RETRY_STEPS.has(event.step)) return 'retried'
  if (isLast && orderStatus === 'Queued') return 'current'
  return 'done'
}

function retryPhrase(retries: number): string {
  if (retries === 0) return ''
  return ` after ${retries} ${retries === 1 ? 'retry' : 'retries'}`
}

/** One line saying where the order is, so the drawing never carries the meaning alone. */
function summarize(events: Event[], status: Order['status']): string {
  const after = retryPhrase(events.filter((event) => RETRY_STEPS.has(event.step)).length)
  if (events.some((event) => FAILED_STEPS.has(event.step)) || status === 'DeadLettered') {
    return `The ERP did not take the order${after}`
  }
  if (status === 'Shipped') return `Order shipped${after}`
  if (status === 'Invoiced') return `Order invoiced${after}`
  if (status === 'Queued') {
    const last = events[events.length - 1]
    return `Waiting for the ERP${after}; last step: ${last ? stepLabel(last.step) : 'none'}`
  }
  if (events.some((event) => event.step === 'Confirm' || event.step === 'Confirmed')) {
    return `Confirmed by the ERP${after}`
  }
  return `Submitted to the ERP${after}`
}

/**
 * The order's timeline as a stepper. The drawing is hidden from assistive tech; the summary line
 * and the timeline table below carry the same facts in text.
 */
export function TimelineStepper({ events, status }: { events: Event[]; status: Order['status'] }) {
  if (events.length === 0) return null
  return (
    <div className={styles.wrap}>
      <ol className={styles.stepper} aria-hidden="true" data-testid="timeline-stepper">
        {events.map((event, index) => {
          const state = stateOf(event, index === events.length - 1, status)
          return (
            <li key={`${event.at}-${index}`} className={`${styles.node} ${styles[state]}`}>
              <span className={styles.mark}>{STATE_MARK[state]}</span>
              <span className={styles.label}>
                {stepLabel(event.step)}
                <span className={styles.state}>{STATE_WORD[state]}</span>
              </span>
            </li>
          )
        })}
      </ol>
      <p className={styles.summary}>{summarize(events, status)}</p>
    </div>
  )
}
