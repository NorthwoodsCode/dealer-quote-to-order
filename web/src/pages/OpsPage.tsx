import { useMemo, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import {
  useGetChaosQuery,
  useGetDemoModeQuery,
  useListErpOrdersQuery,
  useListIntegrationLogQuery,
  useListOutboxQuery,
  useResetDemoMutation,
  useRetryOutboxMutation,
  useSetChaosMutation,
  useSetDemoModeMutation,
  useShipErpOrderMutation,
  type ChaosSettings,
  type ErpConfirmedOrder,
  type IntegrationLogFilter,
  type IntegrationOutcome,
  type OutboxEntry,
} from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import { isPreview } from '../backend'
import { ChaosBanner, CHAOS_MUTATION_KEY } from '../components/ChaosBanner'
import { ChaosPresets } from '../components/ChaosPresets'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { ErpTag } from '../components/ErpTag'
import { ErrorPanel } from '../components/ErrorPanel'
import { OpsOverview } from '../components/OpsOverview'
import { RequireOps } from '../components/RequireOps'
import shared from '../components/Shared.module.css'
import { formatDateTime, formatMoney } from '../lib/format'
import { useDebounced } from '../lib/useDebounced'
import { OpsAgent } from './OpsAgent'
import styles from './OpsPage.module.css'

export const demoClass: DemoClass = 'real'

const POLL_MS = 2000
const TRACE_ID = /^[0-9a-f]{32}$/
const WEB_ORDER = /^W-[0-9]{6}$/
const TRANSACTION_MAX = 40
const OUTCOMES: IntegrationOutcome[] = ['ok', 'error', 'unavailable', 'timeout']

function OrderLink({ webOrderNumber }: { webOrderNumber?: string }) {
  return webOrderNumber ? <Link to={`/orders/${webOrderNumber}`}>{webOrderNumber}</Link> : null
}

function TraceId({ id }: { id?: string }) {
  return id ? (
    <code title={id} className={styles.trace}>
      {id.slice(0, 8)}
    </code>
  ) : null
}

function IntegrationLog() {
  const [traceId, setTraceId] = useState('')
  const [transaction, setTransaction] = useState('')
  const [outcome, setOutcome] = useState<IntegrationOutcome | ''>('')
  const [webOrderNumber, setWebOrderNumber] = useState('')
  const input = useMemo(
    () => ({ traceId, transaction, outcome, webOrderNumber }),
    [traceId, transaction, outcome, webOrderNumber],
  )
  const typed = useDebounced(input, 250)
  const traceValid = typed.traceId === '' || TRACE_ID.test(typed.traceId)
  const transactionValid = typed.transaction.length <= TRANSACTION_MAX
  const orderValid = typed.webOrderNumber === '' || WEB_ORDER.test(typed.webOrderNumber)
  const filter: IntegrationLogFilter = {
    ...(traceValid && typed.traceId && { traceId: typed.traceId }),
    ...(transactionValid && typed.transaction && { transaction: typed.transaction }),
    ...(typed.outcome && { outcome: typed.outcome }),
    ...(orderValid && typed.webOrderNumber && { webOrderNumber: typed.webOrderNumber }),
  }
  const { data, error } = useListIntegrationLogQuery(filter, { pollingInterval: POLL_MS })

  return (
    <section aria-labelledby="log-heading" className={styles.section}>
      <h2 id="log-heading">Integration log</h2>
      <form className={shared.row} onSubmit={(e) => e.preventDefault()} aria-label="Log filter">
        <label>
          Trace id{' '}
          <input
            value={traceId}
            aria-invalid={traceId !== '' && !TRACE_ID.test(traceId)}
            onChange={(e) => setTraceId(e.target.value.trim())}
          />
        </label>
        <label>
          Transaction{' '}
          <input
            value={transaction}
            maxLength={TRANSACTION_MAX}
            onChange={(e) => setTransaction(e.target.value.trim())}
          />
        </label>
        <label>
          Outcome{' '}
          <select
            value={outcome}
            onChange={(e) => setOutcome(e.target.value as IntegrationOutcome | '')}
          >
            <option value="">Any</option>
            {OUTCOMES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        <label>
          Web order number{' '}
          <input
            value={webOrderNumber}
            aria-invalid={webOrderNumber !== '' && !WEB_ORDER.test(webOrderNumber)}
            onChange={(e) => setWebOrderNumber(e.target.value.trim())}
          />
        </label>
      </form>
      {error && <ErrorPanel error={error} />}
      {data && data.length === 0 && <p>No ERP calls match.</p>}
      {data && data.length > 0 && (
        <table className={shared.table}>
          <thead>
            <tr>
              <th scope="col">Time</th>
              <th scope="col">Call</th>
              <th scope="col">Outcome</th>
              <th scope="col">Status</th>
              <th scope="col" className={shared.num}>
                Duration ms
              </th>
              <th scope="col">Trace id</th>
              <th scope="col">Order</th>
            </tr>
          </thead>
          <tbody>
            {data.map((row) => (
              <tr key={row.id}>
                <td>{formatDateTime(row.at)}</td>
                <td>
                  {row.program} / {row.transaction}
                </td>
                <td>{row.errorCode ? `${row.outcome} (${row.errorCode})` : row.outcome}</td>
                <td>{row.statusCode ?? ''}</td>
                <td className={shared.num}>{row.durationMs}</td>
                <td>
                  <TraceId id={row.traceId} />
                </td>
                <td>
                  <OrderLink webOrderNumber={row.webOrderNumber} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}

function OutboxRow({ entry }: { entry: OutboxEntry }) {
  const [retry, { isLoading, error }] = useRetryOutboxMutation()
  const retryable = entry.status === 'Failed' || entry.status === 'Pending'
  return (
    <tr>
      <td>{entry.id}</td>
      <td>
        <OrderLink webOrderNumber={entry.webOrderNumber} />
      </td>
      <td>{entry.status}</td>
      <td>{entry.step}</td>
      <td>
        {entry.attempts}/{entry.maxAttempts}
      </td>
      <td>{entry.nextAttemptAt ? formatDateTime(entry.nextAttemptAt) : ''}</td>
      <td>{entry.lastError ?? ''}</td>
      <td>{entry.erpBatchNumber ?? ''}</td>
      <td>{entry.erpOrderNumber ?? ''}</td>
      <td>
        {retryable && (
          <button
            type="button"
            disabled={isLoading}
            aria-label={`Retry outbox row ${entry.id}`}
            onClick={() => void retry(entry.id)}
          >
            Retry
          </button>
        )}
        {error && <ErrorPanel error={error} />}
      </td>
    </tr>
  )
}

function Outbox() {
  const [deadOnly, setDeadOnly] = useState(false)
  const { data, error } = useListOutboxQuery(deadOnly ? { status: 'Failed' } : undefined, {
    pollingInterval: POLL_MS,
  })
  return (
    <section aria-labelledby="outbox-heading" className={styles.section}>
      <h2 id="outbox-heading">Outbox</h2>
      <label>
        <input type="checkbox" checked={deadOnly} onChange={(e) => setDeadOnly(e.target.checked)} />{' '}
        Dead letters only
      </label>
      {error && <ErrorPanel error={error} />}
      {data && data.length === 0 && <p>The outbox is empty.</p>}
      {data && data.length > 0 && (
        <table className={shared.table}>
          <thead>
            <tr>
              <th scope="col">Id</th>
              <th scope="col">Order</th>
              <th scope="col">Status</th>
              <th scope="col">Step</th>
              <th scope="col">Attempts</th>
              <th scope="col">Next attempt</th>
              <th scope="col">Last error</th>
              <th scope="col">Batch</th>
              <th scope="col">ERP order</th>
              <th scope="col">
                <span className={styles.visuallyHidden}>Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {data.map((entry) => (
              <OutboxRow key={entry.id} entry={entry} />
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}

function ErpOrderRowView({ order }: { order: ErpConfirmedOrder }) {
  const [ship, { data: outcome, isLoading, error }] = useShipErpOrderMutation()
  const shipped = order.shipment !== undefined || outcome !== undefined
  return (
    <tr>
      <td>{order.orno}</td>
      <td>{order.batchOrno}</td>
      <td>{order.cuno}</td>
      <td>{order.cuor ?? ''}</td>
      <td>
        {!shipped && (
          <button
            type="button"
            disabled={isLoading}
            aria-label={`Ship order ${order.orno}`}
            onClick={() => void ship(order.orno)}
          >
            Ship order
          </button>
        )}
        {error && <ErrorPanel error={error} />}
        {outcome && (
          <div role="status">
            Shipped by {outcome.carrier}, BOL {outcome.billOfLading}, {outcome.packCount} packs.
            Invoice {outcome.invoiceNumber} {formatMoney(outcome.invoiceAmount)}. Order{' '}
            <Link to={`/orders/${outcome.webOrderNumber}`}>{outcome.webOrderNumber}</Link> is{' '}
            {outcome.status}.
            {outcome.documents.length > 0 &&
              ` ${outcome.documents.map((document) => document.type).join(' and ')} written.`}
          </div>
        )}
      </td>
    </tr>
  )
}

function ErpOrders() {
  const { data, error } = useListErpOrdersQuery(undefined, { pollingInterval: POLL_MS })
  return (
    <section aria-labelledby="erp-heading" className={styles.section}>
      <h2 id="erp-heading">
        ERP <ErpTag />
      </h2>
      {error && <ErrorPanel error={error} />}
      {data && (
        <>
          <p>
            {data.batches.length} batches, {data.orders.length} confirmed orders
          </p>
          {data.orders.length > 0 && (
            <table className={shared.table}>
              <thead>
                <tr>
                  <th scope="col">ERP order</th>
                  <th scope="col">Batch</th>
                  <th scope="col">Customer</th>
                  <th scope="col">Customer reference</th>
                  <th scope="col">
                    <span className={styles.visuallyHidden}>Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {data.orders.map((order) => (
                  <ErpOrderRowView key={order.orno} order={order} />
                ))}
              </tbody>
            </table>
          )}
        </>
      )}
    </section>
  )
}

interface ChaosFormProps {
  /** The settings the ERP mock reported; the form is remounted when they change. */
  initial: ChaosSettings
  /** True while an Apply is in flight. */
  busy: boolean
  /** The error of the last Apply, if it failed. */
  applyError: unknown
  /** True once an Apply has succeeded. */
  applied: boolean
  onApply: (settings: ChaosSettings) => void
}

function ChaosForm({ initial, busy, applyError, applied, onApply }: ChaosFormProps) {
  const [latencyMs, setLatencyMs] = useState(String(initial.latencyMs ?? 0))
  const [errorRate, setErrorRate] = useState(String(initial.errorRate ?? 0))
  const [down, setDown] = useState(initial.down ?? false)
  const [lose, setLose] = useState(initial.timeoutAfterCommit ?? false)
  const latency = Number(latencyMs)
  const rate = Number(errorRate)
  const valid =
    latencyMs !== '' &&
    errorRate !== '' &&
    Number.isInteger(latency) &&
    latency >= 0 &&
    latency <= 60000 &&
    rate >= 0 &&
    rate <= 1

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    onApply({ latencyMs: latency, errorRate: rate, down, timeoutAfterCommit: lose })
  }

  return (
    <form onSubmit={onSubmit} className={styles.form} aria-label="Chaos settings">
      <label>
        Latency (ms){' '}
        <input
          type="number"
          min={0}
          max={60000}
          step={1}
          value={latencyMs}
          onChange={(e) => setLatencyMs(e.target.value)}
        />
      </label>
      <label>
        Error rate (0 to 1){' '}
        <input
          type="number"
          min={0}
          max={1}
          step={0.1}
          value={errorRate}
          onChange={(e) => setErrorRate(e.target.value)}
        />
      </label>
      <label>
        <input type="checkbox" checked={down} onChange={(e) => setDown(e.target.checked)} /> ERP
        down
      </label>
      <label>
        <input type="checkbox" checked={lose} onChange={(e) => setLose(e.target.checked)} /> Lose
        the next Confirm response (timeoutAfterCommit)
      </label>
      {!valid && <p role="alert">Latency is 0 to 60000 ms and the error rate is 0 to 1.</p>}
      {applyError !== undefined && <ErrorPanel error={applyError} />}
      {applied && applyError === undefined && <p role="status">Chaos settings applied.</p>}
      <div>
        <button type="submit" className={shared.primary} disabled={!valid || busy}>
          Apply
        </button>
      </div>
    </form>
  )
}

function Chaos() {
  const { data, error } = useGetChaosQuery()
  const [apply, { isLoading, error: applyError, isSuccess }] = useSetChaosMutation({
    fixedCacheKey: CHAOS_MUTATION_KEY,
  })
  // Bumped on every preset so the form refills even when the server value did not change.
  const [presetCount, setPresetCount] = useState(0)
  return (
    <section aria-labelledby="chaos-heading" className={styles.section}>
      <h2 id="chaos-heading">Chaos controls</h2>
      {error && <ErrorPanel error={error} />}
      {data && (
        <>
          <ChaosPresets
            busy={isLoading}
            onApply={(settings) => {
              setPresetCount((n) => n + 1)
              void apply(settings)
            }}
          />
          <ChaosForm
            key={`${JSON.stringify(data)}-${presetCount}`}
            initial={data}
            busy={isLoading}
            applyError={applyError}
            applied={isSuccess}
            onApply={(settings) => void apply(settings)}
          />
        </>
      )}
    </section>
  )
}

function PrefixMode() {
  const { data, error } = useGetDemoModeQuery()
  const [setMode, { isLoading, error: saveError }] = useSetDemoModeMutation()
  return (
    <section aria-labelledby="prefix-heading" className={styles.section}>
      <h2 id="prefix-heading">Pre-fix mode</h2>
      <label>
        <input
          type="checkbox"
          checked={data?.naiveRetry ?? false}
          disabled={!data || isLoading}
          onChange={(e) => void setMode({ naiveRetry: e.target.checked })}
        />{' '}
        Pre-fix mode (Demo:NaiveRetry): restart from AddBatchHead on every retry
      </label>
      {(error || saveError) && <ErrorPanel error={error ?? saveError} />}
    </section>
  )
}

function ResetDemo() {
  const [reset, { data, isLoading, error }] = useResetDemoMutation()
  const [asking, setAsking] = useState(false)
  return (
    <section aria-labelledby="reset-heading" className={styles.section}>
      <h2 id="reset-heading">Reset demo</h2>
      <button type="button" onClick={() => setAsking(true)} disabled={isLoading}>
        Reset demo
      </button>
      <ConfirmDialog
        open={asking}
        title="Reset the demo?"
        message="Orders, the cart, the logs and the chaos settings go."
        confirmLabel="Yes, reset"
        busy={isLoading}
        onCancel={() => setAsking(false)}
        onConfirm={() => void reset().finally(() => setAsking(false))}
      />
      {error && <ErrorPanel error={error} />}
      {data && (
        <div role="status">
          <p>Reset in {data.durationMs} ms.</p>
          <ul>
            {Object.entries(data.counts).map(([name, count]) => (
              <li key={name}>
                {name}: {count}
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  )
}

function OpsConsole() {
  return (
    <RequireOps subject="The ops console">
      <OpsOverview />
      <ChaosBanner />
      <p>
        <Link to="/ops/edi">EDI documents, inbox drop and price variance report</Link>
      </p>
      <IntegrationLog />
      <Outbox />
      <ErpOrders />
      <Chaos />
      <PrefixMode />
      <OpsAgent />
      <ResetDemo />
    </RequireOps>
  )
}

/** The operator's view of the ERP integration; it needs the full version and the ops user. */
export function OpsPage({ preview = isPreview }: { preview?: boolean }) {
  return (
    <>
      <h1>Ops console</h1>
      {preview ? (
        <p>
          The ops console needs the full version (<code>./dev.sh</code>). The preview has no ERP,
          outbox, integration log or agent tools.
        </p>
      ) : (
        <OpsConsole />
      )}
    </>
  )
}
