import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useGetOrderQuery, type Order } from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { ErpTag } from '../components/ErpTag'
import { StatusBadge } from '../components/StatusBadge'
import { TimelineStepper } from '../components/TimelineStepper'
import shared from '../components/Shared.module.css'
import { formatDateTime, formatMoney } from '../lib/format'
import styles from './OrderPage.module.css'

export const demoClass: DemoClass = 'real'

function OrderDetails({ order }: { order: Order }) {
  return (
    <>
      <h1>Order {order.webOrderNumber}</h1>
      <p className={shared.row}>
        <StatusBadge status={order.status} />
        {order.erpOrderNumber && (
          <span>
            ERP order {order.erpOrderNumber} <ErpTag />
          </span>
        )}
        {order.status === 'Queued' && <span role="status">Queued: waiting for the ERP</span>}
      </p>
      {order.status === 'DeadLettered' && (
        <p role="alert">
          The ERP did not take this order; an operator can retry it from the ops console.
        </p>
      )}
      <dl className={styles.facts} data-tour="order">
        <dt>PO number</dt>
        <dd>{order.poNumber}</dd>
        {order.jobName && (
          <>
            <dt>Job name</dt>
            <dd>{order.jobName}</dd>
          </>
        )}
        {order.partnerId && (
          <>
            <dt>Source</dt>
            <dd>
              EDI 850 from {order.partnerId}{' '}
              <Link to={`/ops/edi?webOrderNumber=${order.webOrderNumber}`}>EDI documents</Link>
            </dd>
          </>
        )}
        {order.source === 'agent' && (
          <>
            <dt>Source</dt>
            <dd>Agent</dd>
          </>
        )}
        <dt>Customer</dt>
        <dd>{order.customer.name}</dd>
        <dt>Ship to</dt>
        <dd>{order.shipTo.name}</dd>
        <dt>Placed</dt>
        <dd>{formatDateTime(order.submittedAt)}</dd>
        {order.notes && (
          <>
            <dt>Notes</dt>
            <dd>{order.notes}</dd>
          </>
        )}
      </dl>
      {order.shipment && (
        <section aria-labelledby="shipment-heading">
          <h2 id="shipment-heading">Shipment</h2>
          <dl className={styles.facts}>
            <dt>Ship date</dt>
            <dd>{formatDateTime(order.shipment.shippedAt)}</dd>
            <dt>Carrier</dt>
            <dd>
              {order.shipment.carrierName
                ? `${order.shipment.carrierName} (${order.shipment.carrier})`
                : order.shipment.carrier}
            </dd>
            <dt>Bill of lading</dt>
            <dd>{order.shipment.billOfLading}</dd>
            <dt>Packs</dt>
            <dd>{order.shipment.packCount}</dd>
            {order.shipment.ssccs && order.shipment.ssccs.length > 0 && (
              <>
                <dt>SSCC-18</dt>
                <dd>
                  {order.shipment.ssccs.map((sscc) => (
                    <code key={sscc} className={styles.sscc}>
                      {sscc}
                    </code>
                  ))}
                </dd>
              </>
            )}
          </dl>
        </section>
      )}
      {order.invoice && (
        <section aria-labelledby="invoice-heading">
          <h2 id="invoice-heading">Invoice</h2>
          <dl className={styles.facts}>
            <dt>Invoice number</dt>
            <dd>{order.invoice.invoiceNumber}</dd>
            <dt>Amount</dt>
            <dd>{formatMoney(order.invoice.amount, order.invoice.currency)}</dd>
            <dt>Invoice date</dt>
            <dd>{formatDateTime(order.invoice.invoicedAt)}</dd>
          </dl>
        </section>
      )}
      {order.priceConfirmedAtDispatch && (
        <p role="status">
          At least one line kept a cached price because the ERP was unavailable at dispatch.
        </p>
      )}
      <h2>Lines</h2>
      <table className={shared.table}>
        <thead>
          <tr>
            <th scope="col">Line</th>
            <th scope="col">Product</th>
            <th scope="col">Unit</th>
            <th scope="col" className={shared.num}>
              Qty
            </th>
            <th scope="col" className={shared.num}>
              Unit price
            </th>
            <th scope="col" className={shared.num}>
              Extended price
            </th>
          </tr>
        </thead>
        <tbody>
          {order.lines.map((line) => (
            <tr key={line.lineNumber}>
              <td>{line.lineNumber}</td>
              <td>
                <strong>{line.productName}</strong>
                <div className={shared.muted}>{line.productId}</div>
                {line.configuration && <div>{line.configuration.derived.unitLabel}</div>}
              </td>
              <td>{line.uom}</td>
              <td className={shared.num}>{line.qty}</td>
              <td className={shared.num}>{formatMoney(line.unitPrice, order.currency)}</td>
              <td className={shared.num}>{formatMoney(line.extendedPrice, order.currency)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className={styles.total}>Total: {formatMoney(order.total, order.currency)}</p>
      <h2>Timeline</h2>
      <TimelineStepper events={order.timeline} status={order.status} />
      <table className={shared.table}>
        <thead>
          <tr>
            <th scope="col">Step</th>
            <th scope="col">Message</th>
            <th scope="col">Time</th>
            <th scope="col">Trace id</th>
          </tr>
        </thead>
        <tbody>
          {order.timeline.map((event, index) => (
            <tr key={`${event.at}-${index}`}>
              <td>{event.step}</td>
              <td>{event.message}</td>
              <td>{formatDateTime(event.at)}</td>
              <td>{event.traceId && <code title={event.traceId}>{event.traceId}</code>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}

export function OrderPage() {
  const { webOrderNumber = '' } = useParams()
  const [queued, setQueued] = useState(true)
  const { data, isLoading, error } = useGetOrderQuery(webOrderNumber, {
    pollingInterval: queued ? 1000 : 0,
  })
  const stillQueued = !error && (data === undefined || data.status === 'Queued')
  if (queued !== stillQueued) setQueued(stillQueued)
  return (
    <>
      {isLoading && <p>Loading order…</p>}
      {error && <ErrorPanel error={error} />}
      {data && <OrderDetails order={data} />}
      <p>
        <Link to="/products">Keep shopping</Link>
      </p>
    </>
  )
}
