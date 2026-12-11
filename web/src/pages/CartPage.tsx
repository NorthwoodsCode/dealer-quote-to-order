import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import {
  describeProblem,
  isNetworkError,
  problemOf,
  useGetAgentStatusQuery,
  useGetCurrentCartQuery,
  useRemoveCartLineMutation,
  useSubmitOrderMutation,
  useUpdateCartLineMutation,
  type AgentReplayStatus,
  type Cart,
  type CartLine,
  type Session,
} from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import shared from '../components/Shared.module.css'
import { formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'
import styles from './CartPage.module.css'

export const demoClass: DemoClass = 'real'

function LineRow({ line, currency }: { line: CartLine; currency: string }) {
  const [qtyText, setQtyText] = useState(String(line.qty))
  const [updateLine, { isLoading: updating, error: updateError }] = useUpdateCartLineMutation()
  const [removeLine, { isLoading: removing, error: removeError }] = useRemoveCartLineMutation()
  const qty = Number(qtyText)
  const qtyValid = Number.isInteger(qty) && qty >= 1 && qty <= 9999
  const config = line.configuration

  return (
    <tr>
      <td>
        <strong>{line.productName}</strong>
        <div className={shared.muted}>{line.productId}</div>
        {config && (
          <>
            <div>{config.derived.unitLabel}</div>
            <div className={shared.muted}>Lead time {config.leadTimeDays} days</div>
            <details>
              <summary>Selections</summary>
              <dl className={styles.selections}>
                {Object.entries(config.selections).map(([key, value]) => (
                  <div key={key}>
                    <dt>{key}</dt>
                    <dd>{value}</dd>
                  </div>
                ))}
              </dl>
            </details>
          </>
        )}
        {updateError && <div role="alert">{describeProblem(updateError)}</div>}
        {removeError && <div role="alert">{describeProblem(removeError)}</div>}
      </td>
      <td>{line.uom}</td>
      <td>
        <input
          type="number"
          min={1}
          max={9999}
          aria-label={`Quantity for ${line.productName}`}
          value={qtyText}
          aria-invalid={!qtyValid}
          onChange={(e) => setQtyText(e.target.value)}
        />{' '}
        <button
          type="button"
          disabled={!qtyValid || qty === line.qty || updating}
          onClick={() => void updateLine({ id: line.id, qty })}
        >
          Update
        </button>
      </td>
      <td className={shared.num}>
        {line.unitPrice !== undefined ? formatMoney(line.unitPrice, currency) : 'price unavailable'}
      </td>
      <td className={shared.num}>
        {line.extendedPrice !== undefined
          ? formatMoney(line.extendedPrice, currency)
          : 'price unavailable'}
      </td>
      <td>
        <button
          type="button"
          disabled={removing}
          aria-label={`Remove ${line.productName}`}
          onClick={() => void removeLine(line.id)}
        >
          Remove
        </button>
      </td>
    </tr>
  )
}

function CheckoutForm({ session }: { session: Session }) {
  const navigate = useNavigate()
  const [submitOrder, { isLoading, error }] = useSubmitOrderMutation()
  const [poNumber, setPoNumber] = useState('')
  const [jobName, setJobName] = useState('')
  const [notes, setNotes] = useState('')
  const keyRef = useRef<string | null>(null)
  const shipTo = session.shipTo

  const problem = problemOf(error)
  const fieldErrors = problem?.errors ?? {}

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    keyRef.current ??= crypto.randomUUID()
    const result = await submitOrder({
      idempotencyKey: keyRef.current,
      body: {
        poNumber: poNumber.trim(),
        ...(jobName.trim() && { jobName: jobName.trim() }),
        ...(shipTo && { shipToId: shipTo.id }),
        ...(notes.trim() && { notes: notes.trim() }),
      },
    })
    if (result.data) {
      await navigate(`/orders/${result.data.webOrderNumber}`)
    } else if (!isNetworkError(result.error)) {
      keyRef.current = null
    }
  }

  return (
    <form onSubmit={(e) => void onSubmit(e)} className={styles.form} aria-label="Checkout">
      <h2>Checkout</h2>
      <div className={styles.field}>
        <label htmlFor="poNumber">PO number</label>
        <input
          id="poNumber"
          required
          maxLength={20}
          value={poNumber}
          aria-invalid={Boolean(fieldErrors.poNumber)}
          aria-describedby={fieldErrors.poNumber ? 'poNumber-error' : undefined}
          onChange={(e) => setPoNumber(e.target.value)}
        />
        {fieldErrors.poNumber && (
          <p id="poNumber-error" className={shared.error}>
            {fieldErrors.poNumber.join(' ')}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="jobName">Job name</label>
        <input
          id="jobName"
          maxLength={30}
          value={jobName}
          aria-invalid={Boolean(fieldErrors.jobName)}
          aria-describedby={fieldErrors.jobName ? 'jobName-error jobName-help' : 'jobName-help'}
          onChange={(e) => setJobName(e.target.value)}
        />
        <p id="jobName-help" className={shared.muted}>
          Some customers require a job name
        </p>
        {fieldErrors.jobName && (
          <p id="jobName-error" className={shared.error}>
            {fieldErrors.jobName.join(' ')}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="shipTo">Ship to</label>
        <select id="shipTo" defaultValue={shipTo?.id ?? ''}>
          {shipTo ? <option value={shipTo.id}>{shipTo.name}</option> : <option value="">—</option>}
        </select>
      </div>
      <div className={styles.field}>
        <label htmlFor="notes">Notes (optional)</label>
        <textarea
          id="notes"
          maxLength={500}
          value={notes}
          onChange={(e) => setNotes(e.target.value)}
        />
      </div>
      {error && (
        <div role="alert" className={shared.error}>
          {problem?.errors ? <strong>{problem.title}</strong> : describeProblem(error)}
        </div>
      )}
      <button type="submit" className={shared.primary} disabled={isLoading}>
        Place order
      </button>
    </form>
  )
}

function CartContents({ cart, session }: { cart: Cart; session: Session }) {
  return (
    <>
      {cart.agentPrepared && (
        <p role="status" className={styles.agentBanner}>
          Agent-prepared cart: review before submitting.
        </p>
      )}
      {cart.lines.some((line) => line.priceSource === 'stale') && (
        <p role="status">
          Some prices are the last answer the ERP gave; they are confirmed at checkout.
        </p>
      )}
      <table className={shared.table}>
        <thead>
          <tr>
            <th scope="col">Product</th>
            <th scope="col">Unit</th>
            <th scope="col">Quantity</th>
            <th scope="col" className={shared.num}>
              Unit price
            </th>
            <th scope="col" className={shared.num}>
              Extended price
            </th>
            <th scope="col">
              <span className={styles.visuallyHidden}>Actions</span>
            </th>
          </tr>
        </thead>
        <tbody>
          {cart.lines.map((line) => (
            <LineRow key={line.id} line={line} currency={cart.currency} />
          ))}
        </tbody>
      </table>
      <p className={styles.subtotal}>
        Subtotal:{' '}
        {cart.subtotal !== undefined ? formatMoney(cart.subtotal, cart.currency) : 'unavailable'}
      </p>
      <CheckoutForm session={session} />
    </>
  )
}

const STATUS_POLL_MS = 1500

/** Shows the "Replay" badge while a recorded agent run is changing this cart, and keeps the cart fresh. */
function ReplayBadge({ replay }: { replay: AgentReplayStatus }) {
  return (
    <p role="status" className={styles.replay}>
      <span className={styles.replayBadge}>Replay</span>{' '}
      <span>
        {replay.title ?? 'A recorded agent run'}: step {replay.step ?? 0} of {replay.total ?? 0}
      </span>
    </p>
  )
}

export function CartPage() {
  const { session, signedIn, isLoading: sessionLoading } = useBuyer()
  const { data: status } = useGetAgentStatusQuery(undefined, {
    skip: !signedIn,
    pollingInterval: STATUS_POLL_MS,
  })
  const replayActive = status?.replay.active === true
  const {
    data: cart,
    isLoading,
    error,
    refetch,
  } = useGetCurrentCartQuery(undefined, {
    skip: !signedIn,
    pollingInterval: replayActive ? STATUS_POLL_MS : 0,
  })
  const wasActive = useRef(false)
  useEffect(() => {
    // One last read when a replay ends, so the final cart shows without a reload.
    if (wasActive.current && !replayActive) void refetch()
    wasActive.current = replayActive
  }, [replayActive, refetch])

  return (
    <>
      <h1>Your cart</h1>
      {status?.replay.active && <ReplayBadge replay={status.replay} />}
      {sessionLoading && <p>Checking your session…</p>}
      {!sessionLoading && !signedIn && (
        <p>
          <Link to="/sign-in">Sign in</Link> to see your cart.
        </p>
      )}
      {isLoading && <p>Loading cart…</p>}
      {error && <p role="alert">{describeProblem(error)}</p>}
      {cart && cart.lines.length === 0 && (
        <p>
          Your cart is empty. <Link to="/products">Browse products</Link>
        </p>
      )}
      {cart && session && cart.lines.length > 0 && <CartContents cart={cart} session={session} />}
    </>
  )
}
