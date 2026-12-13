import { useGetChaosQuery, useSetChaosMutation } from '../api/storefrontApi'
import { CHAOS_OFF, chaosActive } from './ChaosSettingsText'
import { ErrorPanel } from './ErrorPanel'
import styles from './ChaosBanner.module.css'

/** Shared with the presets so a result shows in one place whichever control made the change. */
export const CHAOS_MUTATION_KEY = 'ops-chaos'

/** Shown at the top of the ops console while any chaos setting is on, with a one-click way out. */
export function ChaosBanner() {
  const { data } = useGetChaosQuery()
  const [setChaos, { isLoading, error }] = useSetChaosMutation({
    fixedCacheKey: CHAOS_MUTATION_KEY,
  })
  const active = data ? chaosActive(data) : []
  if (active.length === 0) return null
  return (
    <div role="status" className={styles.banner}>
      <p className={styles.text}>Chaos on: {active.join(', ')}</p>
      <button type="button" disabled={isLoading} onClick={() => void setChaos(CHAOS_OFF)}>
        Clear chaos
      </button>
      {error !== undefined && <ErrorPanel error={error} />}
    </div>
  )
}
