import { useState, type FormEvent } from 'react'
import {
  describeProblem,
  useGetAgentSettingsQuery,
  useGetAgentStatusQuery,
  useListAgentAuditQuery,
  useListAgentReplayTasksQuery,
  useListDealerTokensQuery,
  useSetAgentSettingsMutation,
  useStartAgentReplayMutation,
  type AgentAuditOutcome,
  type AgentSettings,
  type DealerToken,
} from '../api/storefrontApi'
import shared from '../components/Shared.module.css'
import { formatDateTime } from '../lib/format'
import styles from './OpsPage.module.css'

const POLL_MS = 2000
const AUDIT_LIMIT = 100
const OUTCOMES: AgentAuditOutcome[] = [
  'ok',
  'denied',
  'rejected',
  'disabled',
  'rateLimited',
  'error',
]

interface SwitchesFormProps {
  /** The settings the Api reported; the form is remounted only when a switch itself changes. */
  initial: AgentSettings
  busy: boolean
  saveError: unknown
  saved: boolean
  onSave: (update: { toolsEnabled: boolean; webMcpEnabled: boolean }) => void
}

function SwitchesForm({ initial, busy, saveError, saved, onSave }: SwitchesFormProps) {
  const [toolsEnabled, setToolsEnabled] = useState(initial.toolsEnabled)
  const [webMcpEnabled, setWebMcpEnabled] = useState(initial.webMcpEnabled)

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    onSave({ toolsEnabled, webMcpEnabled })
  }

  return (
    <form onSubmit={onSubmit} className={styles.form} aria-label="Agent switches">
      <label>
        <input
          type="checkbox"
          checked={toolsEnabled}
          onChange={(e) => setToolsEnabled(e.target.checked)}
        />{' '}
        Agent tools enabled (kill switch)
      </label>
      <label>
        <input
          type="checkbox"
          checked={webMcpEnabled}
          onChange={(e) => setWebMcpEnabled(e.target.checked)}
        />{' '}
        WebMCP tools enabled (enableWebMcpTools)
      </label>
      {saveError !== undefined && <p role="alert">{describeProblem(saveError)}</p>}
      {saved && saveError === undefined && <p role="status">Agent switches saved.</p>}
      <div>
        <button type="submit" className={shared.primary} disabled={busy}>
          Save
        </button>
      </div>
    </form>
  )
}

function Switches() {
  const { data, error } = useGetAgentSettingsQuery()
  const [save, { isLoading, error: saveError, isSuccess }] = useSetAgentSettingsMutation()
  return (
    <>
      {error && <p role="alert">{describeProblem(error)}</p>}
      {data && (
        <>
          <SwitchesForm
            key={`${data.toolsEnabled}-${data.webMcpEnabled}`}
            initial={data}
            busy={isLoading}
            saveError={saveError}
            saved={isSuccess}
            onSave={(update) => void save(update)}
          />
          <dl className={styles.facts} aria-label="Agent caps">
            <dt>Largest quantity per line</dt>
            <dd>{data.caps.maxLineQuantity}</dd>
            <dt>Most lines in a cart</dt>
            <dd>{data.caps.maxCartLines}</dd>
            <dt>Tool calls per minute</dt>
            <dd>{data.caps.rateLimitPerMinute}</dd>
          </dl>
        </>
      )}
    </>
  )
}

function ReplayTasks() {
  const { data: tasks, error } = useListAgentReplayTasksQuery()
  const { data: status } = useGetAgentStatusQuery(undefined, { pollingInterval: POLL_MS })
  const [start, { error: startError, isLoading }] = useStartAgentReplayMutation()
  const replay = status?.replay
  return (
    <>
      <h3>Replay tasks</h3>
      <p>
        Recorded tool calls run as the task&apos;s dealer, one call at a time. No model runs. Reset
        the demo first so the cart starts empty.
      </p>
      {error && <p role="alert">{describeProblem(error)}</p>}
      {startError !== undefined && <p role="alert">{describeProblem(startError)}</p>}
      {replay?.active && (
        <p role="status">
          Replaying {replay.title ?? replay.taskId}: step {replay.step ?? 0} of {replay.total ?? 0}
        </p>
      )}
      {tasks && tasks.length === 0 && <p>No replay tasks were found.</p>}
      {tasks && tasks.length > 0 && (
        <table className={shared.table}>
          <thead>
            <tr>
              <th scope="col">Task</th>
              <th scope="col">Dealer</th>
              <th scope="col" className={shared.num}>
                Calls
              </th>
              <th scope="col" className={shared.num}>
                Expected lines
              </th>
              <th scope="col">
                <span className={styles.visuallyHidden}>Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {tasks.map((task) => (
              <tr key={task.id}>
                <td>
                  <strong>{task.title}</strong>
                  <div className={shared.muted}>{task.prompt}</div>
                </td>
                <td>{task.customerId}</td>
                <td className={shared.num}>{task.steps}</td>
                <td className={shared.num}>{task.expectedLines}</td>
                <td>
                  <button
                    type="button"
                    aria-label={`Replay ${task.title}`}
                    disabled={isLoading || replay?.active === true}
                    onClick={() => void start(task.id)}
                  >
                    Replay
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  )
}

function TokenRow({ entry }: { entry: DealerToken }) {
  const [copy, setCopy] = useState<'idle' | 'copied' | 'failed'>('idle')
  async function onCopy() {
    try {
      await navigator.clipboard.writeText(entry.token)
      setCopy('copied')
    } catch {
      setCopy('failed')
    }
  }
  return (
    <tr>
      <td>{entry.customerName}</td>
      <td>{entry.customerId}</td>
      <td>
        <code className={styles.trace}>{entry.token}</code>
      </td>
      <td>
        <button
          type="button"
          aria-label={`Copy token for ${entry.customerName}`}
          onClick={() => void onCopy()}
        >
          Copy
        </button>
        {copy === 'copied' && <span role="status"> Copied</span>}
        {copy === 'failed' && <span role="alert"> Copy failed</span>}
      </td>
    </tr>
  )
}

function DealerTokens() {
  const { data, error } = useListDealerTokensQuery()
  return (
    <>
      <h3>Dealer tokens</h3>
      <p>
        Demo tokens for an MCP client (<code>DEALER_TOKEN</code>). They only work on this machine.
      </p>
      {error && <p role="alert">{describeProblem(error)}</p>}
      {data && (
        <table className={shared.table}>
          <thead>
            <tr>
              <th scope="col">Dealer</th>
              <th scope="col">Customer id</th>
              <th scope="col">Token</th>
              <th scope="col">
                <span className={styles.visuallyHidden}>Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {data.map((entry) => (
              <TokenRow key={entry.customerId} entry={entry} />
            ))}
          </tbody>
        </table>
      )}
    </>
  )
}

function AuditLog() {
  const [outcome, setOutcome] = useState<AgentAuditOutcome | ''>('')
  const { data, error } = useListAgentAuditQuery(
    { limit: AUDIT_LIMIT, ...(outcome && { outcome }) },
    { pollingInterval: POLL_MS },
  )
  return (
    <>
      <h3>Audit log</h3>
      <form className={shared.row} onSubmit={(e) => e.preventDefault()} aria-label="Audit filter">
        <label>
          Audit outcome{' '}
          <select
            value={outcome}
            onChange={(e) => setOutcome(e.target.value as AgentAuditOutcome | '')}
          >
            <option value="">Any</option>
            {OUTCOMES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
      </form>
      {error && <p role="alert">{describeProblem(error)}</p>}
      {data && data.length === 0 && <p>No agent calls match.</p>}
      {data && data.length > 0 && (
        <table className={shared.table} aria-label="Agent audit">
          <thead>
            <tr>
              <th scope="col">At</th>
              <th scope="col">Channel</th>
              <th scope="col">Tool</th>
              <th scope="col">Outcome</th>
              <th scope="col">Customer</th>
              <th scope="col">Reason</th>
              <th scope="col" className={shared.num}>
                Duration ms
              </th>
            </tr>
          </thead>
          <tbody>
            {data.map((row) => (
              <tr key={row.id}>
                <td>{formatDateTime(row.at)}</td>
                <td>{row.channel}</td>
                <td>{row.tool}</td>
                <td>{row.outcome}</td>
                <td>{row.customerId ?? ''}</td>
                <td>{row.reason ?? ''}</td>
                <td className={shared.num}>{row.durationMs}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  )
}

/** The operator's controls for the agent lane: switches, caps, replay, dealer tokens and the audit log. */
export function OpsAgent() {
  return (
    <section aria-labelledby="agent-heading" className={styles.section}>
      <h2 id="agent-heading">Agent</h2>
      <Switches />
      <ReplayTasks />
      <DealerTokens />
      <AuditLog />
    </section>
  )
}
