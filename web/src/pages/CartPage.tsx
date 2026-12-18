import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import {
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
import { isPreview } from '../backend'
import { ErrorPanel } from '../components/ErrorPanel'
import { OrderReadiness } from '../components/NeedBy'
import type { DemoClass } from '../app/demoClass'
import shared from '../components/Shared.module.css'
import { formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'
import { keepTour } from '../tour/steps'
import styles from './CartPage.module.css'

export const demoClass: DemoClass = 'real'

/** Where a reprice stands: the summary's status line and its button read this. */
type RepriceState = 'idle' | 'running' | 'done' | 'failed' | 'stale'

function priceStatus(hasStale: boolean, state: RepriceState): string {
  if (hasStale) {
    const base = 'Some prices are the last answer the ERP gave; they are confirmed at checkout.'
    if (state === 'failed') return `${base} The last check did not reach the ERP.`
    if (state === 'stale') return `${base} The ERP still has no live price.`
    return base
  }
  return state === 'done' ? 'Prices checked with the ERP just now.' : ''
}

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
        {updateError && <ErrorPanel error={updateError} />}
        {removeError && <ErrorPanel error={removeError} />}
      </td>
      <td>{line.uom}</td>
      <td>
        <input
          type="number"
          min={1}
          max={9999}
          aria-label={`Quantity for ${line.productName}`}
          className={styles.qtyInput}
          value={qtyText}
          aria-invalid={!qtyValid}
          onChange={(e) => setQtyText(e.target.value)}
        />{' '}
        <button
          type="button"
          className={styles.lineButton}
          disabled={!qtyValid || qty === line.qty || updating}
          onClick={() => void updateLine({ id: line.id, qty })}
        >
          Update
        </button>
      </td>
      <td className={shared.num}>
        {line.unitPrice !== undefined ? formatMoney(line.unitPrice, currency) : 'price unavailable'}
        {line.priceSource === 'stale' && (
          <div>
            <span className={styles.staleChip}>Stale price</span>
          </div>
        )}
      </td>
      <td className={shared.num}>
        {line.extendedPrice !== undefined
          ? formatMoney(line.extendedPrice, currency)
          : 'price unavailable'}
      </td>
      <td>
        <button
          type="button"
          className={styles.lineButton}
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

const PO_MAX = 20

function CheckoutForm({ session }: { session: Session }) {
  const navigate = useNavigate()
  const location = useLocation()
  const [submitOrder, { isLoading, error }] = useSubmitOrderMutation()
  const [poNumber, setPoNumber] = useState('')
  const [jobName, setJobName] = useState('')
  const [notes, setNotes] = useState('')
  const [poMissing, setPoMissing] = useState(false)
  const poRef = useRef<HTMLInputElement>(null)
  const keyRef = useRef<string | null>(null)
  const shipTo = session.shipTo

  const problem = problemOf(error)
  const fieldErrors = problem?.errors ?? {}
  const poError = poMissing ? 'Enter a PO number.' : fieldErrors.poNumber?.join(' ')
  const jobError = fieldErrors.jobName?.join(' ')

  async function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (!poNumber.trim()) {
      setPoMissing(true)
      poRef.current?.focus()
      return
    }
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
      if (isPreview) window.dispatchEvent(new Event('northwoods:preview-order-submitted'))
      await navigate({
        pathname: `/orders/${result.data.webOrderNumber}`,
        search: keepTour(location.search),
      })
    } else if (!isNetworkError(result.error)) {
      keyRef.current = null
    }
  }

  return (
    <form
      noValidate
      onSubmit={(e) => void onSubmit(e)}
      className={styles.form}
      aria-label="Checkout"
      data-tour="checkout"
    >
      <h2>Checkout</h2>
      <div className={styles.field}>
        <label htmlFor="poNumber">PO number</label>
        <input
          id="poNumber"
          ref={poRef}
          required
          maxLength={PO_MAX}
          value={poNumber}
          aria-invalid={Boolean(poError)}
          aria-describedby={poError ? 'poNumber-error poNumber-count' : 'poNumber-count'}
          onChange={(e) => {
            setPoNumber(e.target.value)
            if (e.target.value.trim()) setPoMissing(false)
          }}
        />
        <p id="poNumber-count" className={shared.muted}>
          {poNumber.length} of {PO_MAX} characters
        </p>
        {poError && (
          <p id="poNumber-error" className={shared.error}>
            {poError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="jobName">Job name</label>
        <input
          id="jobName"
          maxLength={30}
          value={jobName}
          aria-invalid={Boolean(jobError)}
          aria-describedby={jobError ? 'jobName-error jobName-help' : 'jobName-help'}
          onChange={(e) => setJobName(e.target.value)}
        />
        <p id="jobName-help" className={shared.muted}>
          Some customers need a job name on every order.
        </p>
        {jobError && (
          <p id="jobName-error" className={shared.error}>
            {jobError}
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
      {error &&
        (problem?.errors ? (
          <div role="alert" className={shared.error}>
            <strong>{problem.title}</strong>
          </div>
        ) : (
          <ErrorPanel error={error} />
        ))}
      <button type="submit" className={shared.primary} disabled={isLoading}>
        Place order
      </button>
    </form>
  )
}

function CartContents({
  cart,
  session,
  repriceState,
  onReprice,
}: {
  cart: Cart
  session: Session
  repriceState: RepriceState
  onReprice: () => void
}) {
  const hasStale = cart.lines.some((line) => line.priceSource === 'stale')
  const lineCount = cart.lines.length
  const running = repriceState === 'running'
  const statusRef = useRef<HTMLParagraphElement>(null)
  useEffect(() => {
    // The button can leave with the stale lines; the result is read from the status line instead.
    if (repriceState === 'done' || repriceState === 'failed' || repriceState === 'stale') {
      statusRef.current?.focus()
    }
  }, [repriceState])
  return (
    <>
      {cart.agentPrepared && (
        <p role="status" className={styles.agentBanner}>
          Agent-prepared cart: review before submitting.
        </p>
      )}
      <div className={styles.layout}>
        <div className={styles.lines}>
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
        </div>
        <aside className={styles.summary} aria-label="Order summary">
          <h2>Order summary</h2>
          <p className={shared.muted}>{lineCount === 1 ? '1 line' : `${lineCount} lines`}</p>
          <p className={styles.subtotal}>
            Subtotal:{' '}
            {cart.subtotal !== undefined
              ? formatMoney(cart.subtotal, cart.currency)
              : 'unavailable'}
          </p>
          <p role="status" className={styles.priceStatus} tabIndex={-1} ref={statusRef}>
            {priceStatus(hasStale, repriceState)}
          </p>
          <OrderReadiness lines={cart.lines} />
          {(hasStale || running) && (
            <button
              type="button"
              className={styles.reprice}
              aria-disabled={running}
              onClick={() => {
                if (!running) onReprice()
              }}
            >
              {running ? 'Repricing...' : 'Reprice now'}
            </button>
          )}
          <CheckoutForm session={session} />
        </aside>
      </div>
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
  const [repriceState, setRepriceState] = useState<RepriceState>('idle')
  const wasActive = useRef(false)
  useEffect(() => {
    // One last read when a replay ends, so the final cart shows without a reload.
    if (wasActive.current && !replayActive) void refetch()
    wasActive.current = replayActive
  }, [replayActive, refetch])

  async function reprice() {
    setRepriceState('running')
    const result = await refetch()
    if (result.isError) setRepriceState('failed')
    else {
      const stale = result.data?.lines.some((line) => line.priceSource === 'stale') ?? false
      setRepriceState(stale ? 'stale' : 'done')
    }
  }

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
      {error && <ErrorPanel error={error} />}
      {cart && cart.lines.length === 0 && (
        <p>
          Your cart is empty. <Link to="/products">Browse products</Link>
        </p>
      )}
      {cart && session && cart.lines.length > 0 && (
        <CartContents
          cart={cart}
          session={session}
          repriceState={repriceState}
          onReprice={() => void reprice()}
        />
      )}
    </>
  )
}
