import { useState, type FormEvent } from 'react'
import {
  useListEdiFixturesQuery,
  useListEdiPartnersQuery,
  useRunEdiPlaygroundMutation,
  type EdiFixture,
  type EdiPlaygroundResult,
} from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { isPreview } from '../backend'
import {
  EnvelopeView,
  MappingView,
  PurchaseOrderView,
  RawText,
  SegmentsTable,
} from '../components/EdiViews'
import { RequireOps } from '../components/RequireOps'
import shared from '../components/Shared.module.css'
import styles from './EdiPage.module.css'

export const demoClass: DemoClass = 'real'

const CONTENT_MAX = 65536

function Result({ result }: { result: EdiPlaygroundResult }) {
  return (
    <>
      <section aria-labelledby="envelope-heading" className={styles.section}>
        <h2 id="envelope-heading">Envelope validation</h2>
        <EnvelopeView envelope={result.envelope} />
      </section>
      <section aria-labelledby="po-heading" className={styles.section}>
        <h2 id="po-heading">Purchase order</h2>
        {result.document ? <PurchaseOrderView order={result.document} /> : <p>No 850 was read.</p>}
      </section>
      <section aria-labelledby="mapping-heading" className={styles.section} data-tour="mapping">
        <h2 id="mapping-heading">Mapping</h2>
        {result.mapping ? (
          <MappingView mapping={result.mapping} />
        ) : (
          <p>Nothing was mapped: the envelope was not accepted.</p>
        )}
      </section>
      <section aria-labelledby="ack997-heading" className={styles.section}>
        <h2 id="ack997-heading">997 functional acknowledgment</h2>
        {result.ack997 ? (
          <RawText label="997 text" text={result.ack997} />
        ) : (
          <p>No 997: the interchange header could not be read.</p>
        )}
      </section>
      <section aria-labelledby="ack855-heading" className={styles.section}>
        <h2 id="ack855-heading">855 purchase order acknowledgment</h2>
        {result.ack855 ? (
          <RawText label="855 text" text={result.ack855} />
        ) : (
          <p>No 855: the envelope was not accepted, or the profile holds the order.</p>
        )}
      </section>
      <section aria-labelledby="segments-heading" className={styles.section}>
        <h2 id="segments-heading">Segments</h2>
        <SegmentsTable segments={result.segments} />
      </section>
    </>
  )
}

function Playground() {
  const { data: partners, error: partnersError } = useListEdiPartnersQuery()
  const { data: fixtures, error: fixturesError } = useListEdiFixturesQuery()
  const [run, { data: result, isLoading, error: runError }] = useRunEdiPlaygroundMutation()
  const [chosenPartner, setPartner] = useState('')
  const [fixtureName, setFixtureName] = useState('')
  const [content, setContent] = useState('')

  const partnerId = chosenPartner || partners?.[0]?.id || ''
  const partnerFixtures = (fixtures ?? []).filter((fixture) => fixture.partnerId === partnerId)
  const valid = partnerId !== '' && content.trim() !== '' && content.length <= CONTENT_MAX

  function pickFixture(name: string, list: EdiFixture[]) {
    setFixtureName(name)
    const fixture = list.find((candidate) => candidate.name === name)
    if (fixture) setContent(fixture.content)
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    if (valid) void run({ partnerId, content })
  }

  return (
    <>
      <form
        onSubmit={onSubmit}
        className={styles.form}
        aria-label="Playground"
        data-tour="playground"
      >
        {(partnersError || fixturesError) && <ErrorPanel error={partnersError ?? fixturesError} />}
        {partners && partners.length === 0 && <p>No trading partner profiles were found.</p>}
        <div className={shared.row}>
          <label>
            Partner{' '}
            <select
              value={partnerId}
              onChange={(e) => {
                setPartner(e.target.value)
                setFixtureName('')
              }}
            >
              {(partners ?? []).map((partner) => (
                <option key={partner.id} value={partner.id}>
                  {partner.name} ({partner.id})
                </option>
              ))}
            </select>
          </label>
          <label>
            Fixture{' '}
            <select
              value={fixtureName}
              onChange={(e) => pickFixture(e.target.value, partnerFixtures)}
            >
              <option value="">Choose a sample 850</option>
              {partnerFixtures.map((fixture) => (
                <option key={fixture.name} value={fixture.name}>
                  {fixture.title}
                </option>
              ))}
            </select>
          </label>
        </div>
        <label>
          850 content
          <textarea
            className={styles.editor}
            value={content}
            maxLength={CONTENT_MAX}
            spellCheck={false}
            onChange={(e) => setContent(e.target.value)}
          />
        </label>
        {runError && <ErrorPanel error={runError} />}
        <div>
          <button type="submit" className={shared.primary} disabled={!valid || isLoading}>
            Run
          </button>
        </div>
      </form>
      {result && <Result result={result} />}
    </>
  )
}

/** Parses an 850 and shows the 997 and 855 the same C# would write; the full version needs the ops user. */
export function EdiPlaygroundPage({ preview = isPreview }: { preview?: boolean }) {
  return (
    <>
      <h1>EDI playground</h1>
      <p className={styles.note}>
        Paste an X12 850 purchase order or pick a sample, then run it. The playground parses the
        interchange, validates the envelope, maps the lines against the partner profile and contract
        prices, and shows the 997 and 855 it would send. It stores nothing, creates no order and
        skips the duplicate PO check, which needs the history the inbox keeps.
      </p>
      {preview ? (
        <Playground />
      ) : (
        <RequireOps subject="The EDI playground">
          <Playground />
        </RequireOps>
      )}
    </>
  )
}
