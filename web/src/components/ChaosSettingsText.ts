import type { ChaosSettings } from '../api/storefrontApi'

/** Everything off: the ERP mock behaves normally. */
export const CHAOS_OFF: ChaosSettings = {
  latencyMs: 0,
  errorRate: 0,
  down: false,
  timeoutAfterCommit: false,
}

/** What is switched on, in words an operator can read aloud; empty when nothing is. */
export function chaosActive(settings: ChaosSettings): string[] {
  const active: string[] = []
  if (settings.down) active.push('ERP down')
  if ((settings.latencyMs ?? 0) > 0) active.push(`${settings.latencyMs} ms latency`)
  if ((settings.errorRate ?? 0) > 0) {
    active.push(`${Math.round((settings.errorRate ?? 0) * 100)}% of calls fail`)
  }
  if (settings.timeoutAfterCommit) active.push('next Confirm response lost')
  return active
}
