import { Link } from 'react-router'
import type {
  EdiEnvelopeValidation,
  EdiMapping,
  EdiPurchaseOrder,
  EdiReconciliationRow,
  EdiSegment,
} from '../api/storefrontApi'
import { ackCode, formatPercent } from '../lib/edi'
import { formatDateTime, formatMoney, formatSignedMoney } from '../lib/format'
import shared from './Shared.module.css'
import styles from './EdiViews.module.css'

/** A text block for raw X12 and acknowledgments. */
export function RawText({ label, text }: { label: string; text: string }) {
  return (
    <pre className={styles.pre} aria-label={label} tabIndex={0}>
      {text}
    </pre>
  )
}

/** The segments of an interchange, one row each, elements as written. */
export function SegmentsTable({ segments }: { segments: EdiSegment[] }) {
  if (segments.length === 0) return <p>No segments could be read.</p>
  return (
    <div className={styles.scroll}>
      <table className={shared.table} aria-label="Segments">
        <thead>
          <tr>
            <th scope="col" className={shared.num}>
              #
            </th>
            <th scope="col">Segment</th>
            <th scope="col">Elements</th>
          </tr>
        </thead>
        <tbody>
          {segments.map((segment) => (
            <tr key={segment.position}>
              <td className={shared.num}>{segment.position}</td>
              <td>
                <code>{segment.id}</code>
              </td>
              <td className={styles.mono}>{segment.elements.join(' | ')}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/** The envelope outcome: status, control numbers, parties and the X12 error codes. */
export function EnvelopeView({ envelope }: { envelope: EdiEnvelopeValidation }) {
  return (
    <>
      <p>
        <span className={`${styles.status} ${styles[envelope.status]}`}>{envelope.status}</span>
      </p>
      <dl className={styles.facts}>
        {envelope.senderId && (
          <>
            <dt>Sender</dt>
            <dd>{envelope.senderId}</dd>
          </>
        )}
        {envelope.receiverId && (
          <>
            <dt>Receiver</dt>
            <dd>{envelope.receiverId}</dd>
          </>
        )}
        {envelope.interchangeControlNumber && (
          <>
            <dt>Interchange control number</dt>
            <dd>{envelope.interchangeControlNumber}</dd>
          </>
        )}
        {envelope.groupControlNumber && (
          <>
            <dt>Group control number</dt>
            <dd>{envelope.groupControlNumber}</dd>
          </>
        )}
        {envelope.transactionControlNumber && (
          <>
            <dt>Transaction control number</dt>
            <dd>{envelope.transactionControlNumber}</dd>
          </>
        )}
      </dl>
      {envelope.errors.length === 0 ? (
        <p>No envelope errors.</p>
      ) : (
        <ul aria-label="Envelope errors">
          {envelope.errors.map((error, index) => (
            <li key={`${error.code}-${index}`}>
              <code>{error.code}</code> {error.message}
              {error.segmentId && (
                <span className={shared.muted}>
                  {' '}
                  ({error.segmentId}
                  {error.segmentPosition !== undefined && ` at ${error.segmentPosition}`})
                </span>
              )}
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

/** The parsed 850: header facts and its lines. */
export function PurchaseOrderView({ order }: { order: EdiPurchaseOrder }) {
  return (
    <>
      <dl className={styles.facts}>
        <dt>PO number</dt>
        <dd>{order.poNumber}</dd>
        <dt>PO date</dt>
        <dd>{order.poDate}</dd>
        <dt>Purpose and type</dt>
        <dd>
          {order.purpose} / {order.orderType}
        </dd>
        {order.requestedDeliveryDate && (
          <>
            <dt>Requested delivery</dt>
            <dd>{order.requestedDeliveryDate}</dd>
          </>
        )}
        {order.department && (
          <>
            <dt>Department</dt>
            <dd>{order.department}</dd>
          </>
        )}
        {(order.shipToLocationCode || order.shipToName) && (
          <>
            <dt>Ship to</dt>
            <dd>{[order.shipToLocationCode, order.shipToName].filter(Boolean).join(' ')}</dd>
          </>
        )}
        {order.lineCountDeclared !== undefined && (
          <>
            <dt>Lines declared</dt>
            <dd>{order.lineCountDeclared}</dd>
          </>
        )}
      </dl>
      <div className={styles.scroll}>
        <table className={shared.table} aria-label="Purchase order lines">
          <thead>
            <tr>
              <th scope="col">Line</th>
              <th scope="col">Item</th>
              <th scope="col" className={shared.num}>
                Qty
              </th>
              <th scope="col">Unit</th>
              <th scope="col" className={shared.num}>
                Unit price
              </th>
            </tr>
          </thead>
          <tbody>
            {order.lines.map((line) => (
              <tr key={line.lineNumber}>
                <td>{line.lineNumber}</td>
                <td>
                  {Object.entries(line.productIds).map(([qualifier, id]) => (
                    <div key={qualifier}>
                      <span className={shared.muted}>{qualifier}</span> {id}
                    </div>
                  ))}
                  {line.description && <div className={shared.muted}>{line.description}</div>}
                </td>
                <td className={shared.num}>{line.qty}</td>
                <td>{line.uom}</td>
                <td className={shared.num}>{formatMoney(line.unitPrice)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

function ImpactCell({ amount }: { amount?: number }) {
  if (amount === undefined) return <td className={shared.num} />
  const tone = amount > 0 ? styles.positive : amount < 0 ? styles.negative : ''
  return <td className={`${shared.num} ${tone}`}>{formatSignedMoney(amount)}</td>
}

/** The mapping: ship-to, hold and acknowledgment type, then one row per line with variance. */
export function MappingView({ mapping }: { mapping: EdiMapping }) {
  return (
    <>
      <dl className={styles.facts}>
        <dt>Customer</dt>
        <dd>{mapping.customerId}</dd>
        {mapping.shipToId && (
          <>
            <dt>Ship-to</dt>
            <dd>{mapping.shipToId}</dd>
          </>
        )}
        {mapping.requestedDeliveryDate && (
          <>
            <dt>Requested delivery</dt>
            <dd>{mapping.requestedDeliveryDate}</dd>
          </>
        )}
        <dt>Acknowledgment</dt>
        <dd>{mapping.acknowledgmentType}</dd>
      </dl>
      {mapping.shipToError && <p role="alert">{mapping.shipToError}</p>}
      {mapping.hold && (
        <p role="status">The partner profile holds this order for review: no order, no 855.</p>
      )}
      <div className={styles.scroll}>
        <table className={shared.table} aria-label="Mapped lines">
          <thead>
            <tr>
              <th scope="col">Line</th>
              <th scope="col">Item</th>
              <th scope="col">Unit</th>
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
                Accepted at
              </th>
              <th scope="col" className={shared.num}>
                Variance
              </th>
              <th scope="col" className={shared.num}>
                Dollar impact
              </th>
              <th scope="col">Status</th>
            </tr>
          </thead>
          <tbody>
            {mapping.lines.map((line) => (
              <tr key={line.poLineNumber}>
                <td>{line.poLineNumber}</td>
                <td>
                  <div>{line.buyerPartNumber}</div>
                  {line.productId && (
                    <div className={shared.muted}>
                      {line.productId}
                      {line.productName && ` ${line.productName}`}
                    </div>
                  )}
                </td>
                <td>{line.uom ?? ''}</td>
                <td className={shared.num}>{line.qty}</td>
                <td className={shared.num}>{formatMoney(line.poUnitPrice)}</td>
                <td className={shared.num}>
                  {line.contractUnitPrice === undefined ? '' : formatMoney(line.contractUnitPrice)}
                </td>
                <td className={shared.num}>
                  {line.unitPrice === undefined ? '' : formatMoney(line.unitPrice)}
                </td>
                <td className={shared.num}>
                  {line.variancePercent === undefined ? '' : formatPercent(line.variancePercent)}
                  {line.withinTolerance && <div className={shared.muted}>within tolerance</div>}
                </td>
                <ImpactCell amount={line.dollarImpact} />
                <td>
                  <strong>
                    {line.status} ({ackCode(line.status)})
                  </strong>
                  {line.reason && <div className={shared.muted}>{line.reason}</div>}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

function money(amount: number | undefined, currency: string): string {
  return amount === undefined ? '' : formatMoney(amount, currency)
}

/**
 * One row per PO line: the price the 855 acknowledged against the price the 810 invoices, with the
 * signed delta. `showDocument` adds the received time, partner, PO and order columns for the
 * cross-document view.
 */
export function ReconciliationTable({
  rows,
  showDocument = false,
}: {
  rows: EdiReconciliationRow[]
  showDocument?: boolean
}) {
  return (
    <div className={styles.scroll}>
      <table className={shared.table} aria-label="Reconciliation">
        <thead>
          <tr>
            {showDocument && (
              <>
                <th scope="col">Received</th>
                <th scope="col">Partner</th>
                <th scope="col">PO</th>
                <th scope="col">Order</th>
              </>
            )}
            <th scope="col">Line</th>
            <th scope="col">Item</th>
            <th scope="col" className={shared.num}>
              Qty
            </th>
            <th scope="col" className={shared.num}>
              PO price
            </th>
            <th scope="col" className={shared.num}>
              Acknowledged
            </th>
            <th scope="col" className={shared.num}>
              Order price
            </th>
            <th scope="col" className={shared.num}>
              Invoiced
            </th>
            <th scope="col" className={shared.num}>
              Delta
            </th>
            <th scope="col">Comparison</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row, index) => (
            <tr key={`${row.documentId}-${row.lineNumber}-${index}`}>
              {showDocument && (
                <>
                  <td>{formatDateTime(row.receivedAt)}</td>
                  <td>{row.partnerId}</td>
                  <td>{row.poNumber}</td>
                  <td>
                    <Link to={`/orders/${row.webOrderNumber}`}>{row.webOrderNumber}</Link>
                    <div className={shared.muted}>{row.orderStatus}</div>
                  </td>
                </>
              )}
              <td>{row.lineNumber}</td>
              <td>
                <div>{row.buyerPartNumber}</div>
                {row.productId && <div className={shared.muted}>{row.productId}</div>}
              </td>
              <td className={shared.num}>
                {row.qty} {row.uom ?? ''}
              </td>
              <td className={shared.num}>{formatMoney(row.poUnitPrice, row.currency)}</td>
              <td className={shared.num}>{money(row.acknowledgedUnitPrice, row.currency)}</td>
              <td className={shared.num}>{money(row.orderUnitPrice, row.currency)}</td>
              <td className={shared.num}>
                {money(row.invoicedUnitPrice, row.currency)}
                {row.invoiceNumber && <div className={shared.muted}>{row.invoiceNumber}</div>}
              </td>
              <ImpactCell amount={row.delta} />
              <td>{row.comparison === 'differs' ? <strong>differs</strong> : row.comparison}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
