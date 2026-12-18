import type { DemoClass } from '../app/demoClass'
import shared from '../components/Shared.module.css'
import { MATURITY_DAYS, SAMPLE_AS_OF, sampleQuotes } from '../data/quoteOutcomes'
import { formatDate, formatMoney } from '../lib/format'
import { cohortQuotes, type QuoteCohort } from '../lib/quoteOutcomes'
import styles from './QuoteOutcomesPage.module.css'

export const demoClass: DemoClass = 'concept'

function percent(rate: number | undefined): string {
  return rate === undefined ? 'no rate yet' : `${Math.round(rate * 100)}%`
}

function Headline({ cohort }: { cohort: QuoteCohort }) {
  if (cohort.counted === 0) {
    return <p className={styles.headline}>No quote is old enough to count yet.</p>
  }
  return (
    <p className={styles.headline} data-testid="outcomes-headline">
      {`${cohort.converted} of ${cohort.counted} quotes became orders (${percent(cohort.conversionRate)}).`}
    </p>
  )
}

/**
 * What became of the quotes buyers configured: a concept over a synthetic ledger, with the
 * cohort rules a real one would need. Nothing on this page reads live data.
 */
export function QuoteOutcomesPage() {
  const cohort = cohortQuotes(sampleQuotes, SAMPLE_AS_OF, MATURITY_DAYS)
  return (
    <>
      <h1>Quote outcomes</h1>
      <p>
        Every configured door is a quote. This page asks what became of them: which turned into
        orders, which were declined and why, and which went quiet. The numbers below come from
        twelve synthetic quotes read as of {formatDate(cohort.asOf)}; the storefront keeps no quote
        ledger today, so nothing here is live.
      </p>
      <Headline cohort={cohort} />
      <dl className={styles.stats} aria-label="Cohort counts">
        <div className={styles.stat}>
          <dt>Counted</dt>
          <dd>{cohort.counted}</dd>
        </div>
        <div className={styles.stat}>
          <dt>Became orders</dt>
          <dd>{cohort.converted}</dd>
        </div>
        <div className={styles.stat}>
          <dt>Declined with a reason</dt>
          <dd>{cohort.declined}</dd>
        </div>
        <div className={styles.stat}>
          <dt>Unexplained</dt>
          <dd>{cohort.unexplained}</dd>
        </div>
        <div className={styles.stat}>
          <dt>Too young to count</dt>
          <dd>{cohort.young}</dd>
        </div>
        <div className={styles.stat}>
          <dt>Revisions folded in</dt>
          <dd>{cohort.revisions}</dd>
        </div>
      </dl>
      <div className={styles.columns}>
        <section aria-labelledby="weeks-heading">
          <h2 id="weeks-heading">By week configured</h2>
          <table className={shared.table}>
            <thead>
              <tr>
                <th scope="col">Week of</th>
                <th scope="col" className={shared.num}>
                  Counted
                </th>
                <th scope="col" className={shared.num}>
                  Became orders
                </th>
                <th scope="col" className={shared.num}>
                  Rate
                </th>
              </tr>
            </thead>
            <tbody>
              {cohort.weeks.map((week) => (
                <tr key={week.weekOf}>
                  <td>{formatDate(week.weekOf)}</td>
                  <td className={shared.num}>{week.counted}</td>
                  <td className={shared.num}>{week.converted}</td>
                  <td className={shared.num}>{percent(week.converted / week.counted)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
        <section aria-labelledby="chase-heading">
          <h2 id="chase-heading">To chase</h2>
          <p>
            Quotes old enough to count that went quiet, or were declined without a reason. These are
            the missed opportunities a sales desk would call.
          </p>
          <table className={shared.table}>
            <thead>
              <tr>
                <th scope="col">Quote</th>
                <th scope="col">Configured</th>
                <th scope="col" className={shared.num}>
                  Total
                </th>
              </tr>
            </thead>
            <tbody>
              {cohort.toChase.map((chain) => (
                <tr key={chain.id}>
                  <td>{chain.id}</td>
                  <td>{formatDate(chain.createdOn)}</td>
                  <td className={shared.num}>{formatMoney(chain.total)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      </div>
      <section aria-labelledby="rules-heading">
        <h2 id="rules-heading">How the count works</h2>
        <ul className={styles.needs}>
          <li>
            A quote is counted once {cohort.maturityDays} days have passed since it was first
            configured. Younger quotes are left out whatever happened to them, so a quick win cannot
            flatter the rate.
          </li>
          <li>
            A revision counts with its original, once, with the latest outcome; the week it belongs
            to is the week the original was configured.
          </li>
          <li>
            A decline without a reason counts as unexplained, with the quotes that simply went
            quiet.
          </li>
        </ul>
      </section>
      <section aria-labelledby="needs-heading">
        <h2 id="needs-heading">What this needs to become real</h2>
        <ul className={styles.needs}>
          <li>
            A quote ledger the configurator and the cart write to: one row per configured door with
            its total, the buyer and the date, and a revision link when a saved quote is changed.
          </li>
          <li>
            A way for the buyer or the desk to record a decline and its reason, so the unexplained
            bucket shrinks to the quotes nobody followed up.
          </li>
          <li>The maturity window as a setting, since dealers differ on how long a quote lives.</li>
        </ul>
      </section>
    </>
  )
}
