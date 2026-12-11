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
        <HealthCard />
        <SettingsCard />
      </div>
    </>
  )
}
