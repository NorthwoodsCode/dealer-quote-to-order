import { Link, useParams } from 'react-router'
import { useGetEdiDocumentQuery, useGetEdiReconciliationQuery } from '../api/storefrontApi'
import { ErrorPanel } from '../components/ErrorPanel'
import type { DemoClass } from '../app/demoClass'
import { isPreview } from '../backend'
import {
  EnvelopeView,
  MappingView,
  PurchaseOrderView,
  RawText,
  ReconciliationTable,
  SegmentsTable,
} from '../components/EdiViews'
import { RequireOps } from '../components/RequireOps'
import { firstDifference } from '../lib/edi'
import shared from '../components/Shared.module.css'
import { formatDateTime } from '../lib/format'
import styles from './EdiPage.module.css'

export const demoClass: DemoClass = 'real'

function Reconciliation({ documentId }: { documentId: number }) {
  const { data, error } = useGetEdiReconciliationQuery({ documentId })
  const difference = data ? firstDifference(data.rows) : undefined
  const pending = data?.rows.some((row) => row.comparison === 'pending') ?? false
  return (
    <section aria-labelledby="reconciliation-heading" className={styles.section}>
      <h2 id="reconciliation-heading">Acknowledged against invoiced</h2>
      {error && <ErrorPanel error={error} />}
      {data && (
        <>
          {difference ? (
            <p role="status">{difference}</p>
          ) : pending ? (
            <p>Waiting for the invoice.</p>
          ) : (
            <p>Every invoiced line carries its acknowledged price.</p>
          )}
          <ReconciliationTable rows={data.rows} />
        </>
      )}
    </section>
  )
}

function Document({ id }: { id: number }) {
  const { data, isLoading, error } = useGetEdiDocumentQuery(id)
  if (isLoading) return <p>Loading document…</p>
  if (error) return <ErrorPanel error={error} />
  if (!data) return null
  return (
    <>
      <p className={shared.row}>
        <strong>
          {data.direction} {data.type}
        </strong>
        <span>{data.status}</span>
        <span>{data.partnerId}</span>
        <span>{data.fileName}</span>
        <span>{formatDateTime(data.at)}</span>
        {data.webOrderNumber && (
          <Link to={`/orders/${data.webOrderNumber}`}>Order {data.webOrderNumber}</Link>
        )}
      </p>
      {data.summary && <p>{data.summary}</p>}
      <div className={styles.columns}>
        <section aria-labelledby="raw-heading">
          <h2 id="raw-heading">Raw</h2>
          <RawText label="Raw document" text={data.raw} />
        </section>
        <section aria-labelledby="parsed-heading">
          <h2 id="parsed-heading">Parsed segments</h2>
          <SegmentsTable segments={data.segments} />
        </section>
      </div>
      {data.envelope && (
        <section aria-labelledby="envelope-heading" className={styles.section}>
          <h2 id="envelope-heading">Envelope validation</h2>
          <EnvelopeView envelope={data.envelope} />
        </section>
      )}
      {data.document && (
        <section aria-labelledby="po-heading" className={styles.section}>
          <h2 id="po-heading">Purchase order</h2>
          <PurchaseOrderView order={data.document} />
        </section>
      )}
      {data.mapping && (
        <section aria-labelledby="mapping-heading" className={styles.section}>
          <h2 id="mapping-heading">Mapping</h2>
          <MappingView mapping={data.mapping} />
        </section>
      )}
      {data.mapping && data.status === 'Ordered' && <Reconciliation documentId={id} />}
      {data.errors && data.errors.length > 0 && (
        <section aria-labelledby="errors-heading" className={styles.section}>
          <h2 id="errors-heading">Errors</h2>
          <ul>
            {data.errors.map((message, index) => (
              <li key={index}>{message}</li>
            ))}
          </ul>
        </section>
      )}
      <section aria-labelledby="related-heading" className={styles.section}>
        <h2 id="related-heading">Related documents</h2>
        {data.related.length === 0 ? (
          <p>No related documents.</p>
        ) : (
          <ul>
            {data.related.map((related) => (
              <li key={related.id}>
                <Link to={`/ops/edi/${related.id}`}>
                  {related.direction} {related.type} {related.id}
                </Link>{' '}
                {related.status}
                {related.summary && <span className={shared.muted}> {related.summary}</span>}
              </li>
            ))}
          </ul>
        )}
      </section>
    </>
  )
}

/** One EDI document with its raw text and parsed segments side by side; the full version only. */
export function OpsEdiDocumentPage({ preview = isPreview }: { preview?: boolean }) {
  const { id = '' } = useParams()
  const numeric = /^[1-9][0-9]*$/.test(id) ? Number(id) : undefined
  return (
    <>
      <h1>EDI document {id}</h1>
      {preview ? (
        <p>
          The EDI documents need the full version (<code>./dev.sh</code>). The preview keeps no
          documents; the <Link to="/edi/playground">EDI playground</Link> runs in your browser.
        </p>
      ) : (
        <RequireOps subject="The EDI documents">
          {numeric === undefined ? (
            <p role="alert">The document id must be a positive whole number.</p>
          ) : (
            <Document id={numeric} />
          )}
          <p>
            <Link to="/ops/edi">Back to the EDI documents</Link>
          </p>
        </RequireOps>
      )}
    </>
  )
}
