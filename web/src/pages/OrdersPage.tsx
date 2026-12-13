import { Link } from 'react-router'
import { useListOrdersQuery } from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import shared from '../components/Shared.module.css'
import { StatusBadge } from '../components/StatusBadge'
import { formatDateTime, formatMoney } from '../lib/format'
import { useBuyer } from '../lib/useBuyer'

export const demoClass: DemoClass = 'real'

export function OrdersPage() {
  const { signedIn, isLoading: sessionLoading } = useBuyer()
  const { data, isLoading, error } = useListOrdersQuery(undefined, { skip: !signedIn })
  const orders = data ? [...data].sort((a, b) => b.submittedAt.localeCompare(a.submittedAt)) : []

  return (
    <>
      <h1>Your orders</h1>
      {!sessionLoading && !signedIn && (
        <p>
          <Link to="/sign-in">Sign in</Link> to see your orders.
        </p>
      )}
      {isLoading && <p>Loading orders…</p>}
      {error && <ErrorPanel error={error} />}
      {data && orders.length === 0 && (
        <p>
          You have not placed any orders yet. <Link to="/products">Browse products</Link>
        </p>
      )}
      {orders.length > 0 && (
        <table className={shared.table}>
          <thead>
            <tr>
              <th scope="col">Order</th>
              <th scope="col">PO number</th>
              <th scope="col">Job name</th>
              <th scope="col">Status</th>
              <th scope="col">Submitted</th>
              <th scope="col" className={shared.num}>
                Total
              </th>
            </tr>
          </thead>
          <tbody>
            {orders.map((order) => (
              <tr key={order.webOrderNumber}>
                <td>
                  <Link to={`/orders/${order.webOrderNumber}`}>{order.webOrderNumber}</Link>
                  {order.source === 'agent' && <> (Agent)</>}
                </td>
                <td>{order.poNumber}</td>
                <td>{order.jobName}</td>
                <td>
                  <StatusBadge status={order.status} />
                </td>
                <td>{formatDateTime(order.submittedAt)}</td>
                <td className={shared.num}>{formatMoney(order.total, order.currency)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  )
}
