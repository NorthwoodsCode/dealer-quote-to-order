import {
  useGetAgentSettingsQuery,
  useGetChaosQuery,
  useListOutboxQuery,
  type OutboxEntry,
  type OutboxStatus,
} from '../api/storefrontApi'
import { chaosActive } from './ChaosSettingsText'
import styles from './OpsOverview.module.css'

const POLL_MS = 2000

function count(entries: OutboxEntry[] | undefined, status: OutboxStatus): string {
  return entries ? String(entries.filter((entry) => entry.status === status).length) : '…'
}

/** Four at-a-glance facts, each a link down to the section that explains it. */
export function OpsOverview() {
  const pending = useListOutboxQuery({ status: 'Pending' }, { pollingInterval: POLL_MS })
  const failed = useListOutboxQuery({ status: 'Failed' }, { pollingInterval: POLL_MS })
  const agent = useGetAgentSettingsQuery()
  const chaos = useGetChaosQuery()
  const agentText = agent.data ? (agent.data.toolsEnabled ? 'on' : 'off') : '…'
  const chaosText = chaos.data ? (chaosActive(chaos.data).length > 0 ? 'on' : 'off') : '…'
  const tiles = [
    {
      key: 'pending',
      text: `Outbox pending: ${count(pending.data, 'Pending')}`,
      href: '#outbox-heading',
    },
    {
      key: 'failed',
      text: `Outbox failed: ${count(failed.data, 'Failed')}`,
      href: '#outbox-heading',
    },
    { key: 'agent', text: `Agent: ${agentText}`, href: '#agent-heading' },
    { key: 'chaos', text: `Chaos: ${chaosText}`, href: '#chaos-heading' },
  ]
  return (
    <ul className={styles.tiles} aria-label="Ops overview">
      {tiles.map((tile) => (
        <li key={tile.key}>
          <a href={tile.href} className={styles.tile}>
            {tile.text}
          </a>
        </li>
      ))}
    </ul>
  )
}
