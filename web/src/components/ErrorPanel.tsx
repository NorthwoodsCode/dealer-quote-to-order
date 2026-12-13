import { useState } from 'react'
import type { ReactNode } from 'react'
import { problemOf, problemSentence } from '../api/storefrontApi'
import styles from './ErrorPanel.module.css'

/**
 * A failed request as a support rep needs it: the problem's title and detail in one sentence, then
 * the trace id with a copy button, so the dealer can quote it and the rep can find the log line.
 */
export function ErrorPanel({
  error,
  lead,
  children,
}: {
  error: unknown
  /** Context in front of the problem sentence, such as "Price unavailable." */
  lead?: string
  children?: ReactNode
}) {
  const traceId = problemOf(error)?.traceId
  const [copied, setCopied] = useState(false)

  async function copy() {
    if (typeof traceId !== 'string') return
    try {
      await navigator.clipboard.writeText(traceId)
      setCopied(true)
    } catch {
      setCopied(false)
    }
  }

  return (
    <div role="alert" className={styles.panel}>
      <p className={styles.sentence}>
        {lead ? `${lead} ` : ''}
        {problemSentence(error)}
      </p>
      {typeof traceId === 'string' && (
        <p className={styles.trace}>
          Trace id <code className={styles.code}>{traceId}</code>
          <button type="button" className={styles.copy} onClick={() => void copy()}>
            {copied ? 'Copied' : 'Copy trace id'}
          </button>
        </p>
      )}
      {children}
    </div>
  )
}
