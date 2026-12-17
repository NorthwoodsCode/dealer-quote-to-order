import { Link } from 'react-router'
import { useGetHealthQuery, useGetSettingsQuery } from '../api/storefrontApi'
import type { DemoClass } from '../app/demoClass'
import { isPreview } from '../backend'
import { TourLink } from '../tour/TourLink'
import { FlowStrip } from '../components/FlowStrip'
import shared from '../components/Shared.module.css'
import styles from './HomePage.module.css'

export const demoClass: DemoClass = 'real'

function HealthCard() {
  const { data, isLoading, isError } = useGetHealthQuery()
  return (
    <div className={styles.statusItem} role="group" aria-labelledby="health-heading">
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
    </div>
  )
}

function SettingsCard() {
  const { data, isLoading, isError } = useGetSettingsQuery()
  return (
    <div className={styles.statusItem} role="group" aria-labelledby="settings-heading">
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
    </div>
  )
}

export function HomePage() {
  return (
    <>
      <section className={styles.hero} data-tour="hero">
        <h1>Dealer quote-to-order demo</h1>
        <p>Configure a door, price it for your account, and follow the order to the ERP.</p>
        <div className={shared.row}>
          <Link to="/configure/entry-door" className={`${shared.primary} ${styles.heroLink}`}>
            Configure a door
          </Link>
          <Link to="/products" className={`${styles.secondary} ${styles.heroLink}`}>
            Browse products
          </Link>
          {isPreview && (
            <TourLink className={`${styles.secondary} ${styles.heroLink}`}>Take the tour</TourLink>
          )}
        </div>
      </section>
      <FlowStrip />
      <div className={styles.cards}>
        <section className={styles.card} aria-labelledby="cta-products">
          <h2 id="cta-products">Browse products</h2>
          <p>Search the catalog and see your contract prices.</p>
          <Link to="/products" className={styles.cardLink}>
            See the catalog
          </Link>
        </section>
        <section className={styles.card} aria-labelledby="cta-configure">
          <h2 id="cta-configure">Configure a door</h2>
          <p>Choose options, see the rules react, and price the unit.</p>
          <Link to="/configure/entry-door" className={styles.cardLink}>
            Open the door builder
          </Link>
        </section>
        <section className={styles.card} aria-labelledby="cta-cart">
          <h2 id="cta-cart">Your cart</h2>
          <p>Review lines and place an order with a PO number.</p>
          <Link to="/cart" className={styles.cardLink}>
            Review your cart
          </Link>
        </section>
      </div>
      <section className={styles.status} aria-label="System status">
        <HealthCard />
        <SettingsCard />
      </section>
    </>
  )
}
