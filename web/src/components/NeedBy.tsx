import shared from './Shared.module.css'
import { formatDate } from '../lib/format'
import {
  addDays,
  assessNeedBy,
  leadTimeLabel,
  needByMessage,
  orderLeadTime,
  todayIso,
  type LeadTimeLine,
} from '../lib/needBy'
import { useNeedBy } from '../lib/useNeedBy'
import styles from './NeedBy.module.css'

const EMPTY_HINT = 'Enter the date the job needs it to see whether this lead time meets it.'
const SIMULATED_NOTE =
  'Simulated: calendar days from today; no plant calendar, stock or capacity check.'

/**
 * The need-by date field and its verdict: the lead time added to today, against the date the job
 * needs the door. The date is shared with the cart through the session.
 */
export function NeedBy({ leadTimeDays, id }: { leadTimeDays: number; id: string }) {
  const [needBy, setNeedBy] = useNeedBy()
  const today = todayIso()
  const outcome = needBy ? assessNeedBy(today, leadTimeDays, needBy) : undefined
  return (
    <div className={styles.needBy}>
      <label htmlFor={id}>Needed on site</label>
      <input
        id={id}
        type="date"
        min={today}
        value={needBy}
        onChange={(e) => setNeedBy(e.target.value)}
      />
      <p
        role="status"
        className={outcome && !outcome.met ? `${styles.late} ${shared.error}` : styles.status}
      >
        {outcome ? needByMessage(outcome, leadTimeDays) : EMPTY_HINT}
      </p>
      <p className={shared.muted}>{SIMULATED_NOTE}</p>
    </div>
  )
}

/** The order's earliest ship date, set by its slowest line, with the need-by field under it. */
export function OrderReadiness({ lines }: { lines: readonly LeadTimeLine[] }) {
  const lead = orderLeadTime(lines)
  const readyOn = formatDate(addDays(todayIso(), lead.leadTimeDays))
  return (
    <section aria-labelledby="delivery-heading" className={styles.readiness}>
      <h3 id="delivery-heading">Delivery</h3>
      <p>
        {lead.setBy
          ? `Earliest ship date ${readyOn}, set by the ${leadTimeLabel(lead.leadTimeDays)} of ${lead.setBy}.`
          : `Every line ships from stock: ready to ship ${readyOn}.`}
      </p>
      <NeedBy leadTimeDays={lead.leadTimeDays} id="cart-need-by" />
    </section>
  )
}
