import { Link } from 'react-router'
import { useGetHealthQuery, useGetSettingsQuery } from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import styles from './HomePage.module.css'

export const demoClass: DemoClass = 'real'

function HealthCard() {
  const { data, isLoading, isError } = useGetHealthQuery()
  return (
    <section className={styles.card} aria-labelledby="health-heading">
      <h2 id="health-heading">Api health</h2>
      {isLoading && <p>Loading…</p>}
      {isError && <p>Api is unreachable</p>}
      {data && (
        <dl>
          <dt>Status</dt>
          <dd>{data.status}</dd>
          <dt>Database</dt>
          <dd>{data.database}</dd>
          <dt>Version</dt>
          <dd>{data.version}</dd>
        </dl>
      )}
    </section>
  )
}

function SettingsCard() {
  const { data, isLoading, isError } = useGetSettingsQuery()
  return (
    <section className={styles.card} aria-labelledby="settings-heading">
      <h2 id="settings-heading">Demo settings</h2>
      {isLoading && <p>Loading…</p>}
      {isError && <p>Settings are unavailable</p>}
      {data && (
        <dl>
          <dt>realTimePricing</dt>
          <dd>{String(data.realTimePricing)}</dd>
          <dt>realTimeInventory</dt>
          <dd>{String(data.realTimeInventory)}</dd>
          <dt>storefrontAccess</dt>
          <dd>{data.storefrontAccess}</dd>
          <dt>enableWebMcpTools</dt>
          <dd>{String(data.enableWebMcpTools)}</dd>
        </dl>
      )}
    </section>
  )
}

export function HomePage() {
  return (
    <>
      <h1>Dealer quote-to-order demo</h1>
      <div className={styles.cards}>
        <section className={styles.card} aria-labelledby="cta-products">
          <h2 id="cta-products">Browse products</h2>
          <p>Search the catalog and see your contract prices.</p>
          <Link to="/products">Browse products</Link>
        </section>
        <section className={styles.card} aria-labelledby="cta-configure">
          <h2 id="cta-configure">Configure a door</h2>
          <p>Choose options, see the rules react, and price the unit.</p>
          <Link to="/configure/entry-door">Configure a door</Link>
        </section>
        <section className={styles.card} aria-labelledby="cta-cart">
          <h2 id="cta-cart">Your cart</h2>
          <p>Review lines and place an order with a PO number.</p>
          <Link to="/cart">Your cart</Link>
        </section>
      </div>
      <div className={styles.cards}>
        <HealthCard />
        <SettingsCard />
      </div>
    </>
  )
}
