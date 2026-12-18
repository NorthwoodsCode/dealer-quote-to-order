import { useMemo, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import {
  useDropEdiDocumentMutation,
  useGetEdiReconciliationQuery,
  useGetEdiVarianceReportQuery,
  useListEdiDocumentsQuery,
  useListEdiFixturesQuery,
  useListEdiPartnersQuery,
  type EdiDirection,
  type EdiDocumentFilter,
  type EdiDocumentStatus,
  type EdiDocumentType,
  type EdiVarianceRow,
} from '../api/storefrontApi'
import { ReconciliationTable } from '../components/EdiViews'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { isPreview } from '../backend'
import { RequireOps } from '../components/RequireOps'
import shared from '../components/Shared.module.css'
import { formatPercent, reconciliationSummary, reconciliationVerdict } from '../lib/edi'
import { formatDateTime, formatMoney, formatSignedMoney } from '../lib/format'
import styles from './EdiPage.module.css'

export const demoClass: DemoClass = 'real'

const POLL_MS = 2000
const WEB_ORDER = /^W-[0-9]{6}$/
const DIRECTIONS: EdiDirection[] = ['inbound', 'outbound']
const TYPES: EdiDocumentType[] = ['850', '997', '855', '856', '810', 'unknown']
const STATUSES: EdiDocumentStatus[] = [
  'Received',
  'Rejected',
  'Duplicate',
  'Held',
  'Failed',
  'Ordered',
  'Sent',
]

function Documents() {
  const { data: partners } = useListEdiPartnersQuery()
  const [params] = useSearchParams()
  const [partnerId, setPartnerId] = useState('')
  const [direction, setDirection] = useState<EdiDirection | ''>('')
  const [type, setType] = useState<EdiDocumentType | ''>('')
  const [status, setStatus] = useState<EdiDocumentStatus | ''>('')
  const queryOrder = params.get('webOrderNumber') ?? ''
  const webOrderNumber = WEB_ORDER.test(queryOrder) ? queryOrder : ''
  const filter = useMemo<EdiDocumentFilter>(
    () => ({
      ...(partnerId && { partnerId }),
      ...(direction && { direction }),
      ...(type && { type }),
      ...(status && { status }),
      ...(webOrderNumber && { webOrderNumber }),
    }),
    [partnerId, direction, type, status, webOrderNumber],
  )
  const { data, error } = useListEdiDocumentsQuery(filter, { pollingInterval: POLL_MS })

  return (
    <section aria-labelledby="documents-heading" className={styles.section}>
      <h2 id="documents-heading">Documents</h2>
      <form
        className={shared.row}
        onSubmit={(e) => e.preventDefault()}
        aria-label="Document filter"
      >
        <label>
          Partner{' '}
          <select value={partnerId} onChange={(e) => setPartnerId(e.target.value)}>
            <option value="">Any</option>
            {(partners ?? []).map((partner) => (
              <option key={partner.id} value={partner.id}>
                {partner.id}
              </option>
            ))}
          </select>
        </label>
        <label>
          Direction{' '}
          <select
            value={direction}
            onChange={(e) => setDirection(e.target.value as EdiDirection | '')}
          >
            <option value="">Any</option>
            {DIRECTIONS.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        <label>
          Type{' '}
          <select value={type} onChange={(e) => setType(e.target.value as EdiDocumentType | '')}>
            <option value="">Any</option>
            {TYPES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        <label>
          Status{' '}
          <select
            value={status}
            onChange={(e) => setStatus(e.target.value as EdiDocumentStatus | '')}
          >
            <option value="">Any</option>
            {STATUSES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        {webOrderNumber && (
          <span>
            Order {webOrderNumber} (<Link to="/ops/edi">show all</Link>)
          </span>
        )}
      </form>
      {error && <ErrorPanel error={error} />}
      {data && data.length === 0 && <p>No EDI documents match.</p>}
      {data && data.length > 0 && (
        <table className={shared.table} aria-label="EDI documents">
          <thead>
            <tr>
              <th scope="col">Time</th>
              <th scope="col">Partner</th>
              <th scope="col">Direction</th>
              <th scope="col">Type</th>
              <th scope="col">Status</th>
              <th scope="col">PO</th>
              <th scope="col">Order</th>
              <th scope="col">Summary</th>
            </tr>
          </thead>
          <tbody>
            {data.map((document) => (
              <tr key={document.id}>
                <td>{formatDateTime(document.at)}</td>
                <td>{document.partnerId}</td>
                <td>{document.direction}</td>
                <td>
                  <Link
                    to={`/ops/edi/${document.id}`}
                    aria-label={`Open ${document.type} document ${document.id}`}
                  >
                    {document.type}
                  </Link>
                </td>
                <td>{document.status}</td>
                <td>{document.poNumber ?? ''}</td>
                <td>
                  {document.webOrderNumber && (
                    <Link to={`/orders/${document.webOrderNumber}`}>{document.webOrderNumber}</Link>
                  )}
                </td>
                <td>
                  {document.summary ?? ''}
                  {document.hasVariance && <strong> (price variance)</strong>}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}

function DropForm() {
  const { data: partners } = useListEdiPartnersQuery()
  const { data: fixtures } = useListEdiFixturesQuery()
  const [drop, { data: dropped, isLoading, error }] = useDropEdiDocumentMutation()
  const [chosenPartner, setPartner] = useState('')
  const [fixture, setFixture] = useState('')
  const partnerId = chosenPartner || partners?.[0]?.id || ''
  const options = (fixtures ?? []).filter((candidate) => candidate.partnerId === partnerId)
  const name = fixture || options[0]?.name || ''

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (partnerId && name) void drop({ partnerId, body: { fixture: name } })
  }

  return (
    <section aria-labelledby="drop-heading" className={styles.section}>
      <h2 id="drop-heading">Drop a fixture</h2>
      <p className={styles.note}>
        Writes the sample 850 into the partner&apos;s inbox folder. The watcher picks it up within a
        second or two and the documents appear above.
      </p>
      <form className={shared.row} onSubmit={onSubmit} aria-label="Drop a fixture">
        <label>
          Partner{' '}
          <select
            value={partnerId}
            onChange={(e) => {
              setPartner(e.target.value)
              setFixture('')
            }}
          >
            {(partners ?? []).map((partner) => (
              <option key={partner.id} value={partner.id}>
                {partner.id}
              </option>
            ))}
          </select>
        </label>
        <label>
          Fixture{' '}
          <select value={name} onChange={(e) => setFixture(e.target.value)}>
            {options.map((option) => (
              <option key={option.name} value={option.name}>
                {option.name}
              </option>
            ))}
          </select>
        </label>
        <button
          type="submit"
          className={shared.primary}
          disabled={!partnerId || !name || isLoading}
        >
          Drop fixture
        </button>
      </form>
      {error && <ErrorPanel error={error} />}
      {dropped && (
        <p role="status">
          Dropped {dropped.fileName} into the {dropped.partnerId} inbox.
        </p>
      )}
    </section>
  )
}

function totalsByPartner(rows: EdiVarianceRow[]): [string, number][] {
  const totals = new Map<string, number>()
  for (const row of rows) totals.set(row.partnerId, row.partnerTotalImpact)
  return [...totals]
}

function VarianceReport() {
  const { data, error } = useGetEdiVarianceReportQuery(undefined, { pollingInterval: POLL_MS })
  return (
    <section aria-labelledby="variance-heading" className={styles.section}>
      <h2 id="variance-heading">Price variance report</h2>
      {error && <ErrorPanel error={error} />}
      {data && data.length === 0 && <p>No PO line has been priced away from the contract yet.</p>}
      {data && data.length > 0 && (
        <>
          <p>
            {totalsByPartner(data).map(([partnerId, total]) => (
              <span key={partnerId}>
                Total impact for {partnerId}: <strong>{formatSignedMoney(total)}</strong>{' '}
              </span>
            ))}
          </p>
          <table className={shared.table} aria-label="Variance report">
            <thead>
              <tr>
                <th scope="col">Received</th>
                <th scope="col">Partner</th>
                <th scope="col">PO</th>
                <th scope="col">Order</th>
                <th scope="col">Line</th>
                <th scope="col">Item</th>
                <th scope="col" className={shared.num}>
                  Qty
                </th>
                <th scope="col" className={shared.num}>
                  PO price
                </th>
                <th scope="col" className={shared.num}>
                  Contract price
                </th>
                <th scope="col" className={shared.num}>
                  Variance
                </th>
                <th scope="col" className={shared.num}>
                  Dollar impact
                </th>
                <th scope="col" className={shared.num}>
                  Running impact
                </th>
                <th scope="col">Action</th>
              </tr>
            </thead>
            <tbody>
              {data.map((row) => (
                <tr key={`${row.partnerId}-${row.poNumber}-${row.lineNumber}-${row.receivedAt}`}>
                  <td>{formatDateTime(row.receivedAt)}</td>
                  <td>{row.partnerId}</td>
                  <td>{row.poNumber}</td>
                  <td>
                    {row.webOrderNumber && (
                      <Link to={`/orders/${row.webOrderNumber}`}>{row.webOrderNumber}</Link>
                    )}
                  </td>
                  <td>{row.lineNumber}</td>
                  <td>
                    {row.buyerPartNumber}
                    <div className={shared.muted}>{row.productId}</div>
                  </td>
                  <td className={shared.num}>
                    {row.qty} {row.uom}
                  </td>
                  <td className={shared.num}>{formatMoney(row.poUnitPrice)}</td>
                  <td className={shared.num}>{formatMoney(row.contractUnitPrice)}</td>
                  <td className={shared.num}>
                    {formatPercent(row.variancePercent)}
                    {row.withinTolerance && <div className={shared.muted}>within tolerance</div>}
                  </td>
                  <td className={shared.num}>{formatSignedMoney(row.dollarImpact)}</td>
                  <td className={shared.num}>{formatSignedMoney(row.partnerRunningImpact)}</td>
                  <td>{row.action}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </section>
  )
}

function Reconciliation() {
  const { data, error } = useGetEdiReconciliationQuery({}, { pollingInterval: POLL_MS })
  const [differencesOnly, setDifferencesOnly] = useState(false)
  const rows = (data?.rows ?? []).filter((row) => !differencesOnly || row.comparison === 'differs')
  return (
    <section aria-labelledby="reconciliation-heading" className={styles.section}>
      <h2 id="reconciliation-heading">Acknowledged against invoiced</h2>
      <p className={styles.note}>
        The price each 855 acknowledged against the price the 810 invoices, per PO line. The
        variance report above measures the PO against the contract; this measures what the partner
        was told against what it is billed. A line of an order with no invoice yet is pending.
      </p>
      {error && <ErrorPanel error={error} />}
      {data && data.rows.length === 0 && <p>No EDI order to compare yet.</p>}
      {data && data.rows.length > 0 && (
        <>
          <p>
            {data.partners.map((partner) => (
              <span key={`${partner.partnerId}-${partner.currency}`}>
                {reconciliationSummary(partner)}{' '}
              </span>
            ))}
          </p>
          <label>
            <input
              type="checkbox"
              checked={differencesOnly}
              onChange={(e) => setDifferencesOnly(e.target.checked)}
            />{' '}
            Only differences
          </label>
          {rows.length === 0 ? (
            <p>{reconciliationVerdict(data.rows)}</p>
          ) : (
            <ReconciliationTable rows={rows} showDocument />
          )}
        </>
      )}
    </section>
  )
}

/** Documents, inbox drop, variance report and reconciliation; they need the full version and the ops user. */
export function OpsEdiPage({ preview = isPreview }: { preview?: boolean }) {
  return (
    <>
      <h1>EDI documents</h1>
      {preview ? (
        <p>
          The EDI documents need the full version (<code>./dev.sh</code>). The preview has no inbox,
          outbox, order history, variance report or reconciliation; the{' '}
          <Link to="/edi/playground">EDI playground</Link> runs in your browser.
        </p>
      ) : (
        <RequireOps subject="The EDI documents">
          <Documents />
          <DropForm />
          <VarianceReport />
          <Reconciliation />
        </RequireOps>
      )}
    </>
  )
}
